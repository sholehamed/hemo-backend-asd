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
           x.Api.DownstreamPathTemplate=="/Identity/HemoMasterData/SupplySourceLookup"||
           x.Api.DownstreamPathTemplate=="/Identity/HemoMasterData/BankEquipmentLookup"));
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
