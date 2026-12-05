using Application.Common.Exceptions;
using Application.Common.Models;
namespace Application.Core.MasterData_core;

// Administrative delegation is not a clinical execution grant.
public static class HemoAdminPolicy
{
    public const string Marker="HEMO-DEMO-ST02:Admin";
    public static Task<bool> IsAdmin(IApplicationDbContext db,UserRoleInfo actor,CancellationToken ct=default)
        =>db.Role.AnyAsync(r=>r.GUID==actor.RoleGuid&&r.Gkey>2&&r.OrgLocationGUID==actor.OrgLocationGUID&&r.ConvertID==Marker,ct);
    public static IQueryable<Role> ManagedRoles(IApplicationDbContext db,UserRoleInfo actor)
        =>db.Role.Where(r=>r.OrgLocationGUID==actor.OrgLocationGUID&&r.Gkey>2&&r.GUID!=actor.RoleGuid&&r.ConvertID!=Marker);
    // Pending accounts use the existing conversion marker, not a second Identity store.
    public static string UserMarker(Guid org)=>"HEMO-R06-USER:"+org.ToString("N");
    // One-way transition: revocation of the last assignment must never restore deletability.
    public static string AssignedUserMarker(Guid org)=>UserMarker(org)+":ASSIGNED";
    public static bool IsProvisionedUser(User user,Guid org)=>user.ConvertID==UserMarker(org)||user.ConvertID==AssignedUserMarker(org);
    public static IQueryable<Role> AssignableRoles(IApplicationDbContext db,UserRoleInfo actor)
    {
        var allowed=DelegableApis(db);
        return ManagedRoles(db,actor).Where(r=>!db.RoleAccess.Any(g=>g.RoleGUID==r.GUID&&
            (!g.ApiGUID.HasValue||!allowed.Any(a=>a.MenuGUID==g.MenuGUID&&a.ApiGUID==g.ApiGUID.Value))));
    }
    public static IQueryable<User> ManagedUsers(IApplicationDbContext db,UserRoleInfo actor)
    {
        var marker=UserMarker(actor.OrgLocationGUID);
        var assignedMarker=AssignedUserMarker(actor.OrgLocationGUID);
        var roles=AssignableRoles(db,actor);
        return db.User.Where(u=>u.GUID!=actor.UserGuid&&
            (u.ConvertID==marker||u.ConvertID==assignedMarker||u.UserRoles.Any(r=>r.OrgLocationGUID==actor.OrgLocationGUID))&&
            !u.UserRoles.Any(r=>r.OrgLocationGUID!=actor.OrgLocationGUID||!roles.Any(a=>a.GUID==r.RoleGUID))&&
            !u.UserInvites.Any(i=>i.OrgLocationGUID!=actor.OrgLocationGUID&&i.UserAccepted==true&&i.OrgLocationAccepted==true)&&
            !u.OrgLocations.Any(o=>o.GUID!=actor.OrgLocationGUID));
    }
    public static async Task RequireUser(IApplicationDbContext db,UserRoleInfo actor,Guid user,CancellationToken ct)
    {
        if(!await ManagedUsers(db,actor).AnyAsync(u=>u.GUID==user,ct))throw new ForbiddenAccessException();
    }
    public static async Task RequireAssignment(IApplicationDbContext db,UserRoleInfo actor,Guid user,Guid role,Guid org,CancellationToken ct)
    {
        await RequireUser(db,actor,user,ct);
        if(org!=actor.OrgLocationGUID||!await AssignableRoles(db,actor).AnyAsync(r=>r.GUID==role,ct))
            throw new ForbiddenAccessException();
    }
    public static IQueryable<Menu> DelegableMenus(IApplicationDbContext db)
        =>db.Menu.Where(m=>!m.IsPublic&&m.routerLink!=null&&
            (m.routerLink=="/admission"||m.routerLink.StartsWith("/admission/")||
             m.routerLink=="/hemo/requests"||m.routerLink.StartsWith("/hemo/requests/")||
             m.routerLink=="/hemo/bank"||m.routerLink.StartsWith("/hemo/bank/")||
             m.routerLink=="/hemo/transfusion"||m.routerLink.StartsWith("/hemo/transfusion/")||
             m.routerLink=="/hemo/hv"||m.routerLink.StartsWith("/hemo/hv/")||
             m.routerLink=="/hemo/quality"||m.routerLink.StartsWith("/hemo/quality/")||
             m.routerLink=="/hemo/dashboard"||m.routerLink.StartsWith("/hemo/dashboard/")||
             m.routerLink=="/hemo/master-data/lookup"||m.routerLink=="/hemo/master-data/care-lookup"||
             m.routerLink=="/hemo/master-data/location-history"||m.routerLink=="/hemo/master-data/insurance-lookup"||
             m.routerLink=="/hemo/master-data/bank-reference-lookup"));
    public static IQueryable<MenuApi> DelegableApis(IApplicationDbContext db)
        =>db.MenuApi.Where(x=>DelegableMenus(db).Any(m=>m.GUID==x.MenuGUID)&&x.Api.Active&&!x.Api.IsPublic&&
          (x.Api.DownstreamPathTemplate.StartsWith("/Identity/PatientAdmission")||
           x.Api.DownstreamPathTemplate.StartsWith("/Identity/BloodRequest/")||
           x.Api.DownstreamPathTemplate.StartsWith("/Identity/BloodBank/")||
           x.Api.DownstreamPathTemplate.StartsWith("/Identity/Transfusion/")||
           x.Api.DownstreamPathTemplate.StartsWith("/Identity/Hemovigilance/")||
           x.Api.DownstreamPathTemplate.StartsWith("/Identity/HemoQuality/")||
           x.Api.DownstreamPathTemplate=="/Identity/HemoMasterData/Capabilities"||
           x.Api.DownstreamPathTemplate=="/Identity/HemoMasterData/PhysicianLookup"||
           x.Api.DownstreamPathTemplate=="/Identity/HemoMasterData/CareBedLookup"||
           x.Api.DownstreamPathTemplate=="/Identity/HemoMasterData/InsuranceLookup"||
           x.Api.DownstreamPathTemplate=="/Identity/HemoMasterData/AdmissionTypeLookup"||
           x.Api.DownstreamPathTemplate=="/Identity/HemoMasterData/AdmissionAlertLookup"||
           x.Api.DownstreamPathTemplate=="/Identity/HemoMasterData/SupplySourceLookup"||
           x.Api.DownstreamPathTemplate=="/Identity/HemoMasterData/BankEquipmentLookup"));
    // Metadata inspection does not confer permission to execute or modify the listed API.
    public static IQueryable<MenuApi> InspectableLinks(IApplicationDbContext db,UserRoleInfo actor)
    {
        var delegable=DelegableApis(db);
        return db.MenuApi.Where(x=>delegable.Any(a=>a.GUID==x.GUID)||
            db.RoleAccess.Any(g=>g.RoleGUID==actor.RoleGuid&&g.MenuGUID==x.MenuGUID&&g.ApiGUID==x.ApiGUID));
    }
    public static IQueryable<Menu> InspectableMenus(IApplicationDbContext db,UserRoleInfo actor)
    {
        var links=InspectableLinks(db,actor);
        return db.Menu.Where(m=>db.Menu.Any(a=>a.Path.StartsWith(m.Path)&&links.Any(l=>l.MenuGUID==a.GUID)));
    }
    public static IQueryable<Api> InspectableApis(IApplicationDbContext db,UserRoleInfo actor)
    {
        var links=InspectableLinks(db,actor);
        return db.Api.Where(a=>links.Any(l=>l.ApiGUID==a.GUID));
    }
    // The template's generic filter accepts entity-property paths, so limit these new
    // metadata pages to the fields actually displayed by their existing DTOs.
    public static void RequireInspectionFields<T,TDto>(PageFilter<T,TDto> request,params string[] fields)
        where T:class where TDto:class
    {
        var allowed=fields.ToHashSet(StringComparer.OrdinalIgnoreCase);
        allowed.Add("created");
        if(!allowed.Contains(request.SortBy)||request.Filters==null||request.Filters.Any(f=>!allowed.Contains(f.FilterBy)))
            throw new ForbiddenAccessException();
    }
    public static async Task RequireDelegable(IApplicationDbContext db,Guid menu,IEnumerable<Guid?>? ids,CancellationToken ct)
    {
        if(ids==null)throw new ForbiddenAccessException();
        var values=ids.Distinct().ToArray();
        if(values.Length==0||values.Any(x=>!x.HasValue||x.Value==Guid.Empty))throw new ForbiddenAccessException();
        var keys=values.Select(x=>x!.Value).ToArray();
        if(await DelegableApis(db).Where(x=>x.MenuGUID==menu&&keys.Contains(x.ApiGUID)).Select(x=>x.ApiGUID).Distinct().CountAsync(ct)!=keys.Length)
            throw new ForbiddenAccessException();
    }
}
