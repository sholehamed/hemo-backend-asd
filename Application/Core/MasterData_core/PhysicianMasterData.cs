using Application.Common.Exceptions;
using Application.Common.Models;
using Application.Common.Utility.Security;
using Application.Core.PatientAdmission_core;

namespace Application.Core.MasterData_core;

public record PhysicianProfileRow(Guid Guid,Guid UserGuid,string Name,string MedicalCouncilNumber,string? Specialty,bool Active,bool Selectable,byte[] Version);
public record PhysicianCandidate(Guid UserGuid,string Name);
public record PhysicianLookupRow(Guid UserGuid,string Name,string? MedicalCouncilNumber,string? Specialty);
public record PhysicianProfilesQuery(string? Search=null,bool? Active=null,int PageNumber=1,int PageSize=20):IRequest<PaginatedList<PhysicianProfileRow>>;
public record PhysicianCandidatesQuery(string? Search=null,int PageNumber=1,int PageSize=20):IRequest<PaginatedList<PhysicianCandidate>>;
public record PhysicianLookupQuery(string? Search=null,int PageNumber=1,int PageSize=20):IRequest<PaginatedList<PhysicianLookupRow>>;
public record CreatePhysicianProfileCommand(Guid UserGuid,string MedicalCouncilNumber,string? Specialty=null):IRequest<Guid>;
public record EditPhysicianProfileCommand(Guid Guid,string MedicalCouncilNumber,string? Specialty,bool Active,byte[] Version):IRequest;
public record PhysicianCapabilitiesQuery:IRequest<Dictionary<string,bool>>;

public class CreatePhysicianProfileValidator:AbstractValidator<CreatePhysicianProfileCommand>
{
    public CreatePhysicianProfileValidator()
    {
        RuleFor(x=>x.UserGuid).NotEmpty();
        RuleFor(x=>x.MedicalCouncilNumber).NotEmpty().MaximumLength(64).Must(x=>AdmissionRules.NormalizeIdentity(x).Length>0);
        RuleFor(x=>x.Specialty).MaximumLength(200);
    }
}
public class EditPhysicianProfileValidator:AbstractValidator<EditPhysicianProfileCommand>
{
    public EditPhysicianProfileValidator()
    {
        RuleFor(x=>x.Guid).NotEmpty();
        RuleFor(x=>x.MedicalCouncilNumber).NotEmpty().MaximumLength(64).Must(x=>AdmissionRules.NormalizeIdentity(x).Length>0);
        RuleFor(x=>x.Specialty).MaximumLength(200);
        RuleFor(x=>x.Version).Must(x=>x?.Length==8);
    }
}

internal static class MasterDataAccess
{
    internal const string Base="/Identity/HemoMasterData";
    internal static async Task<bool> Can(UserRoleService roles,UserRoleInfo u,string method,string suffix,CancellationToken ct)
    {
        var path=(Base+suffix).ToLower();
        var apis=roles.db.Api.Where(a=>a.Active&&a.APITypeName.ToLower()==method&&a.DownstreamPathTemplate.ToLower()==path);
        // Deliberately explicit, like QualityAccess; no role-name or implicit super-admin clinical grant.
        return await roles.db.RoleAccess.AnyAsync(a=>a.RoleGUID==u.RoleGuid&&
            (a.ApiGUID.HasValue&&apis.Any(api=>api.GUID==a.ApiGUID)||
             !a.ApiGUID.HasValue&&a.Menu.MenuApis.Any(ma=>apis.Any(api=>api.GUID==ma.ApiGUID))),ct);
    }
    internal static async Task<UserRoleInfo> Require(UserRoleService roles,AuthService auth,string method,string suffix,CancellationToken ct)
    {
        var u=await AdmissionScope.GetAssignmentAsync(roles,auth,ct);
        if(!await Can(roles,u,method,suffix,ct))throw new ForbiddenAccessException();
        return u;
    }
}

public class PhysicianMasterDataHandler(UserRoleService roles,AuthService auth):
    IRequestHandler<PhysicianProfilesQuery,PaginatedList<PhysicianProfileRow>>,
    IRequestHandler<PhysicianCandidatesQuery,PaginatedList<PhysicianCandidate>>,
    IRequestHandler<PhysicianLookupQuery,PaginatedList<PhysicianLookupRow>>,
    IRequestHandler<CreatePhysicianProfileCommand,Guid>,
    IRequestHandler<EditPhysicianProfileCommand>,
    IRequestHandler<PhysicianCapabilitiesQuery,Dictionary<string,bool>>
{
    private IApplicationDbContext Db=>roles.db;
    private static string Text(string? s)=>s?.Trim()??"";
    private static async Task<PaginatedList<T>> Page<T>(IQueryable<T> q,int pageNumber,int pageSize,CancellationToken ct)
    {
        var page=Math.Clamp(pageNumber,1,100000);var size=Math.Clamp(pageSize,1,100);
        var count=await q.CountAsync(ct);
        return new PaginatedList<T>(await q.Skip((page-1)*size).Take(size).ToListAsync(ct),count,page,size);
    }
    public async Task<Dictionary<string,bool>> Handle(PhysicianCapabilitiesQuery r,CancellationToken ct)
    {
        var u=await AdmissionScope.GetAssignmentAsync(roles,auth,ct);
        var result=new Dictionary<string,bool>();
        foreach(var (key,suffix) in new[]{("physicianList","/PhysicianList"),("physicianCandidates","/PhysicianCandidates"),("physicianLookup","/PhysicianLookup"),("physicianCreate","/PhysicianCreate"),("physicianEdit","/PhysicianEdit"),("careLocationList","/CareLocationList"),("careLocationCreate","/CareLocationCreate"),("careLocationEdit","/CareLocationEdit"),("careBedLookup","/CareBedLookup"),("referenceCatalogList","/ReferenceCatalogList"),("referenceCatalogCreate","/ReferenceCatalogCreate"),("referenceCatalogEdit","/ReferenceCatalogEdit"),("insuranceLookup","/InsuranceLookup"),("supplySourceLookup","/SupplySourceLookup"),("bankEquipmentLookup","/BankEquipmentLookup")})
            result[key]=await MasterDataAccess.Can(roles,u,"post",suffix,ct);
        return result;
    }
    public async Task<PaginatedList<PhysicianProfileRow>> Handle(PhysicianProfilesQuery r,CancellationToken ct)
    {
        var a=await MasterDataAccess.Require(roles,auth,"post","/PhysicianList",ct);
        // Left join keeps disabled/deleted account profiles administratively visible without exposing account secrets.
        var q=from p in Db.HemoPhysicianProfile.AsNoTracking()
              where p.OrgLocationGUID==a.OrgLocationGUID
              join user in Db.User.AsNoTracking() on p.UserGUID equals user.GUID into users
              from u in users.DefaultIfEmpty()
              select new {Profile=p,Name=u==null?"حساب در دسترس نیست":u.FirstName+" "+u.LastName};
        var s=Text(r.Search);
        if(s.Length>0)q=q.Where(x=>x.Name.Contains(s)||x.Profile.MedicalCouncilNumber.Contains(s));
        if(r.Active.HasValue)q=q.Where(x=>x.Profile.Active==r.Active.Value);
        var eligible=PhysicianDirectory.Eligible(Db,a.OrgLocationGUID);
        var rows=await Page(q.OrderBy(x=>x.Name).ThenBy(x=>x.Profile.GUID)
            .Select(x=>new {x.Profile.GUID,x.Profile.UserGUID,x.Name,x.Profile.MedicalCouncilNumber,x.Profile.Specialty,x.Profile.Active,
                Selectable=x.Profile.Active&&eligible.Any(y=>y.UserGUID==x.Profile.UserGUID),x.Profile.Version}),r.PageNumber,r.PageSize,ct);
        return new PaginatedList<PhysicianProfileRow>(rows.Data.Select(x=>new PhysicianProfileRow(x.GUID,x.UserGUID,x.Name,x.MedicalCouncilNumber,x.Specialty,x.Active,x.Selectable,x.Version)).ToList(),rows.TotalCount,rows.PageNumber,Math.Clamp(r.PageSize,1,100));
    }
    public async Task<PaginatedList<PhysicianCandidate>> Handle(PhysicianCandidatesQuery r,CancellationToken ct)
    {
        var a=await MasterDataAccess.Require(roles,auth,"post","/PhysicianCandidates",ct);
        var q=PhysicianDirectory.Eligible(Db,a.OrgLocationGUID)
            .Where(x=>!Db.HemoPhysicianProfile.IgnoreQueryFilters().Any(p=>p.OrgLocationGUID==a.OrgLocationGUID&&p.UserGUID==x.UserGUID))
            .Select(x=>new {x.UserGUID,Name=x.User.FirstName+" "+x.User.LastName}).Distinct();
        var s=Text(r.Search);if(s.Length>0)q=q.Where(x=>x.Name.Contains(s));
        // EF Core cannot compose Distinct/OrderBy/Where over a positional DTO constructor.
        // Keep the entire query in SQL using a scalar projection; map only the returned page.
        var rows=await Page(q.OrderBy(x=>x.Name).ThenBy(x=>x.UserGUID),r.PageNumber,r.PageSize,ct);
        return new PaginatedList<PhysicianCandidate>(rows.Data.Select(x=>new PhysicianCandidate(x.UserGUID,x.Name)).ToList(),rows.TotalCount,rows.PageNumber,Math.Clamp(r.PageSize,1,100));
    }
    public async Task<PaginatedList<PhysicianLookupRow>> Handle(PhysicianLookupQuery r,CancellationToken ct)
    {
        var a=await MasterDataAccess.Require(roles,auth,"post","/PhysicianLookup",ct);
        var q=from u in PhysicianDirectory.SelectableUsers(Db,a.OrgLocationGUID)
              join p in Db.HemoPhysicianProfile.AsNoTracking().Where(p=>p.OrgLocationGUID==a.OrgLocationGUID&&p.Active)
                on u.GUID equals p.UserGUID into profiles
              from p in profiles.DefaultIfEmpty()
              select new {UserGUID=u.GUID,Name=u.FirstName+" "+u.LastName,MedicalCouncilNumber=p==null?null:p.MedicalCouncilNumber,Specialty=p==null?null:p.Specialty};
        q=q.Where(x=>x.Name.Trim().Length<=100&&x.Name.Trim().Length>0);
        var s=Text(r.Search);if(s.Length>0)q=q.Where(x=>x.Name.Contains(s)||(x.MedicalCouncilNumber!=null&&x.MedicalCouncilNumber.Contains(s)));
        var rows=await Page(q.OrderBy(x=>x.Name).ThenBy(x=>x.UserGUID),r.PageNumber,r.PageSize,ct);
        return new PaginatedList<PhysicianLookupRow>(rows.Data.Select(x=>new PhysicianLookupRow(x.UserGUID,x.Name,x.MedicalCouncilNumber,x.Specialty)).ToList(),rows.TotalCount,rows.PageNumber,Math.Clamp(r.PageSize,1,100));
    }
    private static string Council(string? s)
    {
        var v=AdmissionRules.NormalizeIdentity(s);
        if(v.Length==0||v.Length>64||(s?.Length??0)>64)throw new ServiceExeption("شماره نظام پزشکی معتبر نیست.");
        return v;
    }
    private static string? Specialty(string? s)
    {
        var v=Text(s);if(v.Length>200)throw new ServiceExeption("عنوان تخصص بیش از حد طولانی است.");
        return v.Length==0?null:v;
    }
    private async Task EnsureEligible(Guid org,Guid user,CancellationToken ct)
    {
        if(!await PhysicianDirectory.Eligible(Db,org).AnyAsync(x=>x.UserGUID==user,ct))
            throw new ServiceExeption("کاربر پزشک واجد شرایط در مرکز جاری نیست.");
    }
    public async Task<Guid> Handle(CreatePhysicianProfileCommand r,CancellationToken ct)
    {
        var a=await MasterDataAccess.Require(roles,auth,"post","/PhysicianCreate",ct);
        var council=Council(r.MedicalCouncilNumber);var specialty=Specialty(r.Specialty);
        try
        {
            await using var tx=await ((DbContext)Db).Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable,ct);
            await EnsureEligible(a.OrgLocationGUID,r.UserGuid,ct);
            if(await Db.HemoPhysicianProfile.IgnoreQueryFilters().AnyAsync(x=>x.OrgLocationGUID==a.OrgLocationGUID&&(x.UserGUID==r.UserGuid||x.MedicalCouncilNumber==council),ct))
                throw new ServiceExeption("کاربر یا شماره نظام پزشکی در این مرکز قبلاً ثبت شده است.");
            var p=new HemoPhysicianProfile{OrgLocationGUID=a.OrgLocationGUID,UserGUID=r.UserGuid,MedicalCouncilNumber=council,Specialty=specialty,Active=true};
            Db.HemoPhysicianProfile.Add(p);await Db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return p.GUID;
        }
        catch(Exception e)when(e is DbUpdateException or System.Data.Common.DbException)
        {throw new ServiceExeption("ثبت همزمان یا خطای دیتابیس؛ اطلاعات پزشک را مجدداً بررسی کنید.");}
    }
    public async Task Handle(EditPhysicianProfileCommand r,CancellationToken ct)
    {
        var a=await MasterDataAccess.Require(roles,auth,"post","/PhysicianEdit",ct);
        var council=Council(r.MedicalCouncilNumber);var specialty=Specialty(r.Specialty);
        try
        {
            await using var tx=await ((DbContext)Db).Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable,ct);
            var p=await Db.HemoPhysicianProfile.SingleOrDefaultAsync(x=>x.GUID==r.Guid&&x.OrgLocationGUID==a.OrgLocationGUID,ct)
                ??throw new ServiceExeption("پروفایل پزشک در مرکز جاری یافت نشد.");
            if(r.Version?.Length!=8||!p.Version.SequenceEqual(r.Version))throw new ServiceExeption("نسخه پروفایل تغییر کرده است؛ دوباره بارگذاری کنید.");
            if(r.Active)await EnsureEligible(a.OrgLocationGUID,p.UserGUID,ct);
            if(await Db.HemoPhysicianProfile.IgnoreQueryFilters().AnyAsync(x=>x.OrgLocationGUID==a.OrgLocationGUID&&x.GUID!=p.GUID&&x.MedicalCouncilNumber==council,ct))
                throw new ServiceExeption("شماره نظام پزشکی در این مرکز قبلاً ثبت شده است.");
            p.MedicalCouncilNumber=council;p.Specialty=specialty;p.Active=r.Active;
            await Db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
        }
        catch(Exception e)when(e is DbUpdateException or System.Data.Common.DbException)
        {throw new ServiceExeption("ثبت همزمان یا خطای دیتابیس؛ پروفایل پزشک را مجدداً دریافت کنید.");}
    }
}
