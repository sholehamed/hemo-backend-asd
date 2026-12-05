using Application.Common.Utility.Security;
using Application.Core.MasterData_core;
using Application.Repository.Services;
using Application.Core.User_core.Commands.UpdateUser;
using Application.Core.User_core.Commands.UserBlockUser;
using Application.Core.User_core.Commands.UserLockUser;
using Application.Core.User_core.Commands.UserLogoutByAdmin;
using Application.Core.UserRole_core.Commands.CreateUserRole;
using Application.Core.UserRole_core.Commands.UpdateUserRole;
using Application.Core.RoleAccess_core.Commands.RoleAccessCopyRoleAccess;
using Application.Core.RoleAccess_core.Commands.UpdateRoleAccess;
using Application.Core.RoleAccess_core.Commands.RoleAccessUpdateAccessFromOrglocation;
using Application.Core.UserInvite_core.Commands.UserInviteUpdateUserInvite;
using Infrastructure.Data;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace web.Infrastructure;

public sealed class HemoIamEndpointFilter : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context,EndpointFilterDelegate next)
    {
        var http=context.HttpContext;var ct=http.RequestAborted;
        var path=(http.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText;
        if(string.IsNullOrEmpty(path))return Results.Forbid();
        path="/"+path.Trim('/');
        // Existing role selection and menu/page checks are shared by all clinical roles.
        if(path.Equals("/Identity/RoleAccess/CheckPagePermission",StringComparison.OrdinalIgnoreCase)||
           path.Equals("/Identity/Menu/MenuBindUserMenu",StringComparison.OrdinalIgnoreCase)||
           path.Equals("/Identity/UserRole/GetCurrentUserRoles",StringComparison.OrdinalIgnoreCase))return await next(context);
        // Preserve the template's existing authentication, password recovery and self-service flows.
        if(path.StartsWith("/Identity/User/",StringComparison.OrdinalIgnoreCase)&&
           new[]{"Login","SignUp","RefreshToken","UserLogout","UserResetPassword","UserForgetPassword","GoogleLogin","UserNotificationLoginCommand","GetERPDashboard"}
               .Contains(path.Split('/').Last(),StringComparer.OrdinalIgnoreCase))return await next(context);
        var auth=http.RequestServices.GetRequiredService<AuthService>();
        var users=http.RequestServices.GetRequiredService<UserService>();
        var roles=http.RequestServices.GetRequiredService<UserRoleService>();
        if(http.User.Identity?.IsAuthenticated!=true||auth.GetTokenExpireDate() is not DateTime expiry||expiry<=DateTime.Now||
           !Guid.TryParse(http.User.FindFirst("TokenKey")?.Value,out var token)||!users.CheckToken(token.ToString()))
            return Results.Unauthorized();
        // Recipient self-service requires a valid session, not a facility administrative grant.
        var isInviteInbox=path.Equals("/Identity/UserInvite/BindCurrentUserInvites",StringComparison.OrdinalIgnoreCase)&&HttpMethods.IsPost(http.Request.Method);
        var isInviteResponse=path.Equals("/Identity/UserInvite/UpdateStatusUserInvite",StringComparison.OrdinalIgnoreCase)&&HttpMethods.IsPut(http.Request.Method);
        if(isInviteInbox||isInviteResponse)
        {
            var user=auth.GetUserGUID();
            var current=DateTime.Now;
            if(!await roles.db.User.AnyAsync(u=>u.GUID==user&&!u.Blocked&&!u.Locked&&!u.ForceChangePassword&&(!u.LockoutEndDate.HasValue||u.LockoutEndDate<=current),ct))
                return Results.Forbid();
        }
        if(isInviteInbox)return await next(context);
        if(isInviteResponse)
        {
            var response=context.Arguments.OfType<UserInviteUpdateUserInviteCommand>().SingleOrDefault();
            if(response==null||!await roles.db.UserInvite.AnyAsync(i=>i.GUID==response.GUID&&i.UserGUID==auth.GetUserGUID()&&i.OrgLocationAccepted==true,ct))
                return Results.Forbid();
            return await next(context);
        }
        long key;
        try{key=auth.GetUserRoleGkey();}catch{return Results.Forbid();}
        var now=DateTime.Now;
        if(!await roles.Table.AnyAsync(r=>r.Gkey==key&&r.UserGUID==auth.GetUserGUID()&&r.ExpireDate>now&&
            !r.User.Blocked&&!r.User.Locked&&!r.User.ForceChangePassword&&(!r.User.LockoutEndDate.HasValue||r.User.LockoutEndDate<=now),ct))
            return Results.Forbid();
        var actor=await roles.GetUserRoleInfo();
        if(actor.IsSuperAdmin)return await next(context);
        var method=http.Request.Method.ToLower();var normalized=path.ToLower();
        var apis=roles.db.Api.Where(a=>a.Active&&!a.IsPublic&&a.APITypeName.ToLower()==method&&a.DownstreamPathTemplate.ToLower()==normalized);
        if(!await roles.db.RoleAccess.AnyAsync(a=>a.RoleGUID==actor.RoleGuid&&
            (a.ApiGUID.HasValue&&apis.Any(x=>x.GUID==a.ApiGUID.Value)||!a.ApiGUID.HasValue&&a.Menu.MenuApis.Any(x=>apis.Any(y=>y.GUID==x.ApiGUID))),ct))
            return Results.Forbid();
        var hemoAdmin=await HemoAdminPolicy.IsAdmin(roles.db,actor,ct);
        if(hemoAdmin)
        {
            // The seeded IAM contract is an upper bound, not a substitute for an actual grant.
            var permittedPages=HemoAdminIamSeed.Pages
                .Where(p=>p.Apis.Any(a=>a.Method==method&&a.Api.Equals(path,StringComparison.OrdinalIgnoreCase)))
                .Select(p=>p.Path).ToArray();
            if(permittedPages.Length==0||!await roles.db.RoleAccess.AnyAsync(a=>
                a.RoleGUID==actor.RoleGuid&&a.ApiGUID.HasValue&&
                permittedPages.Contains(a.Menu.routerLink)&&
                a.Menu.MenuApis.Any(link=>link.ApiGUID==a.ApiGUID.Value)&&
                apis.Any(x=>x.GUID==a.ApiGUID.Value),ct))
                return Results.Forbid();
        }
        if(normalized.StartsWith("/identity/user/")||normalized=="/identity/user")
        {
            var target=context.Arguments.Select(x=>x switch {
                UpdateUserCommand v=>v.GUID,UserBlockUserCommand v=>v.GUID,UserLockUserCommand v=>v.GUID,
                UserLogoutByAdminCommand v=>v.GUID,Guid v=>v,_=>Guid.Empty}).FirstOrDefault(x=>x!=Guid.Empty);
            if(hemoAdmin&&target!=Guid.Empty)
            {
                await HemoAdminPolicy.RequireUser(roles.db,actor,target,ct);
                if(method=="delete")
                {
                    // Clinical history must retain its actor. Delete only a never-assigned new account.
                    var marker=HemoAdminPolicy.UserMarker(actor.OrgLocationGUID);
                    if(!await roles.db.User.AnyAsync(u=>u.GUID==target&&u.ConvertID==marker,ct)||
                       await roles.db.UserRole.IgnoreQueryFilters().AnyAsync(r=>r.UserGUID==target,ct)||
                       await roles.db.HemoPhysicianProfile.IgnoreQueryFilters().AnyAsync(p=>p.UserGUID==target,ct)||
                       await roles.db.UserInvite.IgnoreQueryFilters().AnyAsync(i=>i.UserGUID==target,ct))
                        return Results.Forbid();
                }
            }
            else if(target!=Guid.Empty&&(!await roles.db.UserRole.AnyAsync(r=>r.UserGUID==target&&r.OrgLocationGUID==actor.OrgLocationGUID,ct)||
                await roles.db.UserRole.AnyAsync(r=>r.UserGUID==target&&(r.Role.Gkey<=2||r.Role.ConvertID==HemoAdminPolicy.Marker||r.OrgLocationGUID!=actor.OrgLocationGUID),ct)))
                return Results.Forbid();
        }
        var assignedRole=context.Arguments.Select(x=>x switch {CreateUserRoleCommand v=>v.RoleGUID,UpdateUserRoleCommand v=>v.RoleGUID,_=>Guid.Empty}).FirstOrDefault(x=>x!=Guid.Empty);
        if(assignedRole!=Guid.Empty&&await roles.db.Role.AnyAsync(r=>r.GUID==assignedRole&&(r.Gkey<=2||r.ConvertID==HemoAdminPolicy.Marker),ct))
            return Results.Forbid();
        if(hemoAdmin)
        {
            // Shared configuration is inspectable, not mutable, by a facility administrator.
            var endpointGroup=normalized.Split('/')[2];
            if(new[]{"menu","menuapi","api","subsystem","orglocationtype"}.Contains(endpointGroup))
            {
                var allowed=method=="post"&&normalized.EndsWith("/bindpaging")||
                    method=="get"&&(normalized=="/identity/menu/menubindtreemenu"||normalized=="/identity/menuapi/bindbymenu/{menuguid}");
                if(!allowed)return Results.Forbid();
            }
            if(endpointGroup=="userinvite")
            {
                if(!(method=="post"&&(normalized=="/identity/userinvite"||normalized=="/identity/userinvite/bindpaging")||
                     method=="delete"&&normalized=="/identity/userinvite/{guid}"))
                    return Results.Forbid();
            }
            if(endpointGroup=="orglocation"&&!(method=="post"&&(normalized.EndsWith("/bindpaging")||normalized.EndsWith("/simplebindpaging"))||
               method=="get"&&normalized=="/identity/orglocation/{guid}"||method=="put"&&normalized=="/identity/orglocation"))
                return Results.Forbid();
            // These legacy operations are not used by the scoped role editor.
            if(context.Arguments.Any(x=>x is UpdateRoleAccessCommand or RoleAccessUpdateAccessFromOrglocationCommand)||
               normalized=="/identity/roleaccess/findall"||normalized=="/identity/roleaccess/{guid}"&&method=="get"||
               normalized=="/identity/role/findall")return Results.Forbid();
            if(context.Arguments.OfType<RoleAccessCopyRoleAccessCommand>().FirstOrDefault() is {} copy)
            {
                if(await HemoAdminPolicy.ManagedRoles(roles.db,actor).CountAsync(r=>r.GUID==copy.SrcRoleGUID||r.GUID==copy.DestRoleGUID,ct)!=2)
                    return Results.Forbid();
                var grants=await roles.db.RoleAccess.Where(x=>x.RoleGUID==copy.DestRoleGUID).Select(x=>new{x.MenuGUID,x.ApiGUID}).ToListAsync(ct);
                foreach(var group in grants.GroupBy(x=>x.MenuGUID))
                    await HemoAdminPolicy.RequireDelegable(roles.db,group.Key,group.Select(x=>x.ApiGUID),ct);
            }
            if(normalized=="/identity/roleaccess/{guid}"&&method=="delete")
            {
                var id=context.Arguments.OfType<Guid>().SingleOrDefault();
                var grant=await roles.db.RoleAccess.SingleOrDefaultAsync(x=>x.GUID==id,ct);
                if(grant==null||!await HemoAdminPolicy.ManagedRoles(roles.db,actor).AnyAsync(r=>r.GUID==grant.RoleGUID,ct)||
                   await roles.db.RoleAccess.AnyAsync(x=>x.GUID!=id&&x.Path.StartsWith(grant.Path),ct))
                    return Results.Forbid();
                await HemoAdminPolicy.RequireDelegable(roles.db,grant.MenuGUID,new[]{grant.ApiGUID},ct);
            }
        }
        return await next(context);
    }
}
