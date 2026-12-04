using Application.Common.Utility.Security;
using Application.Core.MasterData_core;
using Application.Repository.Services;
using Application.Core.Role_core.Commands.DeleteRole;
using Application.Core.RoleAccess_core.Commands.RoleAccessCopyRoleAccess;
using Application.Core.RoleAccess_core.Commands.UpdateRoleAccess;
using Application.Core.RoleAccess_core.Commands.RoleAccessUpdateAccessFromOrglocation;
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
        path="/"+path.TrimStart('/');
        // Existing role selection and menu/page checks are shared by all clinical roles.
        if(path.Equals("/Identity/RoleAccess/CheckPagePermission",StringComparison.OrdinalIgnoreCase)||
           path.Equals("/Identity/Menu/MenuBindUserMenu",StringComparison.OrdinalIgnoreCase))return await next(context);
        var auth=http.RequestServices.GetRequiredService<AuthService>();
        var users=http.RequestServices.GetRequiredService<UserService>();
        var roles=http.RequestServices.GetRequiredService<UserRoleService>();
        if(http.User.Identity?.IsAuthenticated!=true||auth.GetTokenExpireDate() is not DateTime expiry||expiry<=DateTime.Now||
           !Guid.TryParse(http.User.FindFirst("TokenKey")?.Value,out var token)||!users.CheckToken(token.ToString()))
            return Results.Unauthorized();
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
        if(await HemoAdminPolicy.IsAdmin(roles.db,actor,ct))
        {
            // These legacy operations are not used by the scoped role editor.
            if(context.Arguments.Any(x=>x is UpdateRoleAccessCommand or RoleAccessUpdateAccessFromOrglocationCommand)||
               normalized=="/identity/roleaccess/findall"||normalized=="/identity/roleaccess/{guid}"&&method=="get"||
               normalized=="/identity/role/findall")return Results.Forbid();
        }
        return await next(context);
    }
}
