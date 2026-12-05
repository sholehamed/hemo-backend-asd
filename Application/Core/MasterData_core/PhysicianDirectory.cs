using Application.Common.Exceptions;
using Application.Core.PatientAdmission_core;
namespace Application.Core.MasterData_core;

// Only an active assignment with the existing explicit clinical decision grant qualifies.
// A profile is NOT an authorization grant and does not change any decision workflow.
internal static class PhysicianDirectory
{
    internal static IQueryable<UserRole> Eligible(IApplicationDbContext db,Guid org)
    {
        var now=DateTime.Now;
        var apis=db.Api.Where(a=>a.Active&&a.APITypeName.ToLower()=="post"&&a.DownstreamPathTemplate.ToLower()=="/identity/bloodrequest/decide");
        return db.UserRole.AsNoTracking().Where(r=>r.OrgLocationGUID==org&&r.ExpireDate>now&&
            !r.User.IsDelete&&!r.User.Blocked&&!r.User.Locked&&!r.User.ForceChangePassword&&
            (!r.User.LockoutEndDate.HasValue||r.User.LockoutEndDate<=now)&&!r.Role.IsDelete&&
            db.RoleAccess.Any(a=>a.RoleGUID==r.RoleGUID&&
              (a.ApiGUID.HasValue&&apis.Any(api=>api.GUID==a.ApiGUID.Value)||
               !a.ApiGUID.HasValue&&a.Menu.MenuApis.Any(ma=>apis.Any(api=>api.GUID==ma.ApiGUID)))));
    }

    internal static IQueryable<HemoPhysicianProfile> Selectable(IApplicationDbContext db,Guid org)=>
        db.HemoPhysicianProfile.AsNoTracking().Where(p=>p.OrgLocationGUID==org&&p.Active&&
            Eligible(db,org).Any(r=>r.UserGUID==p.UserGUID));

    internal static async Task<string> ResolveName(IApplicationDbContext db,Guid org,Guid user,CancellationToken ct)
    {
        var name=await Selectable(db,org).Where(p=>p.UserGUID==user)
            .Select(p=>p.User.FirstName+" "+p.User.LastName).SingleOrDefaultAsync(ct);
        name=name?.Trim();
        if(string.IsNullOrWhiteSpace(name)||name.Length>100)
            throw new ServiceExeption("پزشک فعال و دارای مجوز در مرکز جاری یافت نشد یا نام او برای پرونده معتبر نیست.");
        return name;
    }
}
