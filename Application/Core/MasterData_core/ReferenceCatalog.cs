using Application.Common.Exceptions;
using Application.Common.Models;
using Application.Common.Utility.Security;
using Application.Core.BloodBank_core;
using Application.Core.Quality_core;
namespace Application.Core.MasterData_core;

public record ReferenceCatalogRow(Guid Guid,string Name,bool Active,byte[] Version,string? Category=null);
public record ReferenceChoice(Guid Guid,string Name);
public record EquipmentChoice(Guid Guid,string Code,string Name,string Category,string Status,bool Operational);
public record ReferenceCatalogListQuery(string Kind,string? Search=null,bool? Active=null,int PageNumber=1,int PageSize=20):IRequest<PaginatedList<ReferenceCatalogRow>>;
public record ReferenceCatalogCreateCommand(string Kind,string Name,string? Category=null):IRequest<Guid>;
public record AdmissionAlertDefinition(string Code,string Name);
public record AdmissionAlertLookupQuery : IRequest<IReadOnlyList<AdmissionAlertDefinition>>;
public static class AdmissionAlertCodes
{
    public static readonly string[] All=["Allergy","Alloantibody","Leukoreduced","Irradiated"];
    public static bool Valid(string? code)=>All.Contains(code);
}
public record AdmissionTypeLookupQuery(string? Search=null,int PageNumber=1,int PageSize=20):IRequest<PaginatedList<ReferenceChoice>>;
public record ReferenceCatalogEditCommand(string Kind,Guid Guid,string Name,bool Active,byte[] Version):IRequest;
public record InsuranceLookupQuery(string? Search=null,int PageNumber=1,int PageSize=20):IRequest<PaginatedList<ReferenceChoice>>;
public record SupplySourceLookupQuery(string? Search=null,int PageNumber=1,int PageSize=20):IRequest<PaginatedList<ReferenceChoice>>;
public record BankEquipmentLookupQuery(string Purpose,string? Search=null,int PageNumber=1,int PageSize=20):IRequest<PaginatedList<EquipmentChoice>>;

internal static class ReferenceDirectory
{
    internal static async Task<string> Insurance(IApplicationDbContext db,Guid org,Guid id,CancellationToken ct)
        =>await db.HemoInsurance.AsNoTracking().Where(x=>x.OrgLocationGUID==org&&x.GUID==id&&x.Active).Select(x=>x.Name).SingleOrDefaultAsync(ct)
            ??throw new ServiceExeption("بیمه فعال در مرکز جاری یافت نشد.");
    internal static async Task<string> Supply(IApplicationDbContext db,Guid org,Guid id,CancellationToken ct)
        =>await db.HemoSupplySource.AsNoTracking().Where(x=>x.OrgLocationGUID==org&&x.GUID==id&&x.Active).Select(x=>x.Name).SingleOrDefaultAsync(ct)
            ??throw new ServiceExeption("منبع تأمین فعال در مرکز جاری یافت نشد.");
    internal static async Task<HemoEquipment> Equipment(IApplicationDbContext db,Guid org,Guid id,bool receive,CancellationToken ct)
    {
        var e=await db.HemoEquipment.AsNoTracking().SingleOrDefaultAsync(x=>x.OrgLocationGUID==org&&x.GUID==id,ct)
            ??throw new ServiceExeption("تجهیز در مرکز جاری یافت نشد.");
        if(receive&&!QualityRules.CanOperate(e,DateTime.UtcNow))throw new ServiceExeption("تجهیز ثبت‌شده نیازمند بررسی فنی است؛ عملیات بانک خون مجاز نیست.");
        // Do not allow a linked ID to select one equipment and a supplied string to drive another interlock.
        if(!BankValidation.Code(e.Code)||e.Code!=BankValidation.Normalize(e.Code))throw new ServiceExeption("کد شناسنامه تجهیز معتبر نیست.");
        return e;
    }
}

public class ReferenceCatalogHandler(UserRoleService roles,AuthService auth):
    IRequestHandler<ReferenceCatalogListQuery,PaginatedList<ReferenceCatalogRow>>,
    IRequestHandler<ReferenceCatalogCreateCommand,Guid>,IRequestHandler<ReferenceCatalogEditCommand>,
    IRequestHandler<InsuranceLookupQuery,PaginatedList<ReferenceChoice>>,
    IRequestHandler<AdmissionTypeLookupQuery,PaginatedList<ReferenceChoice>>,
    IRequestHandler<AdmissionAlertLookupQuery,IReadOnlyList<AdmissionAlertDefinition>>,
    IRequestHandler<SupplySourceLookupQuery,PaginatedList<ReferenceChoice>>,
    IRequestHandler<BankEquipmentLookupQuery,PaginatedList<EquipmentChoice>>
{
    private IApplicationDbContext Db=>roles.db;
    private static void Kind(string kind){if(kind is not ("Insurance" or "SupplySource" or "AdmissionType" or "AdmissionAlert"))throw new ServiceExeption("نوع اطلاعات پایه معتبر نیست.");}
    private static string Label(string kind,string? name){var s=name?.Trim()??"";if(s.Length==0||s.Length>(kind=="SupplySource"?200:100))throw new ServiceExeption("عنوان اطلاعات پایه معتبر نیست.");return s;}
    private static void Version(byte[] actual,byte[] submitted){if(submitted?.Length!=8||!actual.SequenceEqual(submitted))throw new ServiceExeption("نسخه اطلاعات تغییر کرده است؛ دوباره بارگذاری کنید.");}
    private static async Task<PaginatedList<R>> Page<T,R>(IQueryable<T> q,Func<T,R> map,int number,int size,CancellationToken ct)
    {
        var p=Math.Clamp(number,1,100000);var n=Math.Clamp(size,1,100);
        var count=await q.CountAsync(ct);var data=await q.Skip((p-1)*n).Take(n).ToListAsync(ct);
        return new PaginatedList<R>(data.Select(map).ToList(),count,p,n);
    }
    private async Task<T> Write<T>(Func<Task<T>> work,CancellationToken ct)
    {
        try{await using var tx=await ((DbContext)Db).Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable,ct);
            var result=await work();await Db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return result;}
        catch(Exception e)when(e is DbUpdateException or System.Data.Common.DbException){throw new ServiceExeption("ثبت اطلاعات پایه انجام نشد؛ تکرار عنوان یا تغییر همزمان را بررسی کنید.");}
    }
    public async Task<PaginatedList<ReferenceCatalogRow>> Handle(ReferenceCatalogListQuery r,CancellationToken ct)
    {
        var a=await MasterDataAccess.Require(roles,auth,"post","/ReferenceCatalogList",ct);Kind(r.Kind);var s=r.Search?.Trim()??"";
        if(r.Kind=="AdmissionAlert"){
            var q=Db.HemoAdmissionAlert.AsNoTracking().Where(x=>x.OrgLocationGUID==a.OrgLocationGUID);
            if(r.Active.HasValue)q=q.Where(x=>x.Active==r.Active.Value);if(s.Length>0)q=q.Where(x=>x.Name.Contains(s));
            return await Page(q.OrderBy(x=>x.Category).ThenBy(x=>x.GUID).Select(x=>new{x.GUID,x.Name,x.Active,x.Version,x.Category}),x=>new ReferenceCatalogRow(x.GUID,x.Name,x.Active,x.Version,x.Category),r.PageNumber,r.PageSize,ct);
        }
        if(r.Kind=="AdmissionType"){
            var q=Db.HemoAdmissionType.AsNoTracking().Where(x=>x.OrgLocationGUID==a.OrgLocationGUID);
            if(r.Active.HasValue)q=q.Where(x=>x.Active==r.Active.Value);if(s.Length>0)q=q.Where(x=>x.Name.Contains(s));
            return await Page(q.OrderBy(x=>x.Name).ThenBy(x=>x.GUID).Select(x=>new{x.GUID,x.Name,x.Active,x.Version,x.Category}),x=>new ReferenceCatalogRow(x.GUID,x.Name,x.Active,x.Version,x.Category),r.PageNumber,r.PageSize,ct);
        }
        if(r.Kind=="Insurance"){
            var q=Db.HemoInsurance.AsNoTracking().Where(x=>x.OrgLocationGUID==a.OrgLocationGUID);
            if(r.Active.HasValue)q=q.Where(x=>x.Active==r.Active.Value);if(s.Length>0)q=q.Where(x=>x.Name.Contains(s));
            return await Page(q.OrderBy(x=>x.Name).ThenBy(x=>x.GUID).Select(x=>new{x.GUID,x.Name,x.Active,x.Version}),x=>new ReferenceCatalogRow(x.GUID,x.Name,x.Active,x.Version),r.PageNumber,r.PageSize,ct);
        }
        else{
            var q=Db.HemoSupplySource.AsNoTracking().Where(x=>x.OrgLocationGUID==a.OrgLocationGUID);
            if(r.Active.HasValue)q=q.Where(x=>x.Active==r.Active.Value);if(s.Length>0)q=q.Where(x=>x.Name.Contains(s));
            return await Page(q.OrderBy(x=>x.Name).ThenBy(x=>x.GUID).Select(x=>new{x.GUID,x.Name,x.Active,x.Version}),x=>new ReferenceCatalogRow(x.GUID,x.Name,x.Active,x.Version),r.PageNumber,r.PageSize,ct);
        }
    }
    public async Task<IReadOnlyList<AdmissionAlertDefinition>> Handle(AdmissionAlertLookupQuery r,CancellationToken ct)
    {
        var a=await MasterDataAccess.Require(roles,auth,"post","/AdmissionAlertLookup",ct);
        var rows=await Db.HemoAdmissionAlert.AsNoTracking().Where(x=>x.OrgLocationGUID==a.OrgLocationGUID&&x.Active).Select(x=>new AdmissionAlertDefinition(x.Category,x.Name)).ToListAsync(ct);
        return rows.Where(x=>AdmissionAlertCodes.Valid(x.Code)).ToArray();
    }
    public async Task<PaginatedList<ReferenceChoice>> Handle(AdmissionTypeLookupQuery r,CancellationToken ct)
    {
        var a=await MasterDataAccess.Require(roles,auth,"post","/AdmissionTypeLookup",ct);
        var s=r.Search?.Trim()??"";var q=Db.HemoAdmissionType.AsNoTracking().Where(x=>x.OrgLocationGUID==a.OrgLocationGUID&&x.Active);
        if(s.Length>0)q=q.Where(x=>x.Name.Contains(s));
        return await Page(q.OrderBy(x=>x.Name).ThenBy(x=>x.GUID).Select(x=>new{x.GUID,x.Name}),x=>new ReferenceChoice(x.GUID,x.Name),r.PageNumber,r.PageSize,ct);
    }
    public async Task<PaginatedList<ReferenceChoice>> Handle(InsuranceLookupQuery r,CancellationToken ct)
    {
        var a=await MasterDataAccess.Require(roles,auth,"post","/InsuranceLookup",ct);
        var s=r.Search?.Trim()??"";var q=Db.HemoInsurance.AsNoTracking().Where(x=>x.OrgLocationGUID==a.OrgLocationGUID&&x.Active);
        if(s.Length>0)q=q.Where(x=>x.Name.Contains(s));
        return await Page(q.OrderBy(x=>x.Name).ThenBy(x=>x.GUID).Select(x=>new{x.GUID,x.Name}),x=>new ReferenceChoice(x.GUID,x.Name),r.PageNumber,r.PageSize,ct);
    }
    public async Task<PaginatedList<ReferenceChoice>> Handle(SupplySourceLookupQuery r,CancellationToken ct)
    {
        var a=await MasterDataAccess.Require(roles,auth,"post","/SupplySourceLookup",ct);
        if(!await BankAccess.Can(roles,a,"post","/Receive",ct))throw new ForbiddenAccessException();
        var s=r.Search?.Trim()??"";var q=Db.HemoSupplySource.AsNoTracking().Where(x=>x.OrgLocationGUID==a.OrgLocationGUID&&x.Active);
        if(s.Length>0)q=q.Where(x=>x.Name.Contains(s));
        return await Page(q.OrderBy(x=>x.Name).ThenBy(x=>x.GUID).Select(x=>new{x.GUID,x.Name}),x=>new ReferenceChoice(x.GUID,x.Name),r.PageNumber,r.PageSize,ct);
    }
    public async Task<PaginatedList<EquipmentChoice>> Handle(BankEquipmentLookupQuery r,CancellationToken ct)
    {
        var a=await MasterDataAccess.Require(roles,auth,"post","/BankEquipmentLookup",ct);
        if(r.Purpose is not ("Receive" or "Temperature"))throw new ServiceExeption("نوع انتخاب تجهیز معتبر نیست.");
        if(!await BankAccess.Can(roles,a,"post","/"+r.Purpose,ct))throw new ForbiddenAccessException();
        var now=DateTime.UtcNow;var s=r.Search?.Trim()??"";
        var q=Db.HemoEquipment.AsNoTracking().Where(x=>x.OrgLocationGUID==a.OrgLocationGUID);
        // Receive remains blocked for non-operational equipment; adverse temperature recording remains possible even during Hold.
        if(r.Purpose=="Receive")q=q.Where(x=>x.Status=="Operational"&&(!x.CalibrationDueAt.HasValue||x.CalibrationDueAt>now)&&(!x.MaintenanceDueAt.HasValue||x.MaintenanceDueAt>now));
        if(s.Length>0)q=q.Where(x=>x.Name.Contains(s)||x.Code.Contains(s)||x.Ward.Contains(s));
        return await Page(q.OrderBy(x=>x.Code).ThenBy(x=>x.GUID).Select(x=>new{x.GUID,x.Code,x.Name,x.Category,x.Status,Operational=x.Status=="Operational"&&(!x.CalibrationDueAt.HasValue||x.CalibrationDueAt>now)&&(!x.MaintenanceDueAt.HasValue||x.MaintenanceDueAt>now)}),x=>new EquipmentChoice(x.GUID,x.Code,x.Name,x.Category,x.Status,x.Operational),r.PageNumber,r.PageSize,ct);
    }
    public async Task<Guid> Handle(ReferenceCatalogCreateCommand r,CancellationToken ct)
    {
        var a=await MasterDataAccess.Require(roles,auth,"post","/ReferenceCatalogCreate",ct);Kind(r.Kind);var s=Label(r.Kind,r.Name);
        return await Write(async()=>{
            if(r.Kind=="AdmissionAlert"){
                if(!AdmissionAlertCodes.Valid(r.Category))throw new ServiceExeption("کد بالینی هشدار معتبر نیست.");
                if(await Db.HemoAdmissionAlert.IgnoreQueryFilters().AnyAsync(x=>x.OrgLocationGUID==a.OrgLocationGUID&&x.Category==r.Category,ct))throw new ServiceExeption("تعریف این هشدار قبلاً ثبت شده است.");
                var alert=new HemoAdmissionAlert{OrgLocationGUID=a.OrgLocationGUID,Name=s,Category=r.Category!};Db.HemoAdmissionAlert.Add(alert);return alert.GUID;
            }
            if(r.Kind=="AdmissionType"){
                if(r.Category is not ("Inpatient" or "Emergency" or "Outpatient"))throw new ServiceExeption("طبقه‌بندی نوع پذیرش معتبر نیست.");
                if(await Db.HemoAdmissionType.IgnoreQueryFilters().AnyAsync(x=>x.OrgLocationGUID==a.OrgLocationGUID&&x.Name==s,ct))throw new ServiceExeption("نوع پذیرش تکراری است.");
                var type=new HemoAdmissionType{OrgLocationGUID=a.OrgLocationGUID,Name=s,Category=r.Category};Db.HemoAdmissionType.Add(type);return type.GUID;
            }
            if(r.Kind=="Insurance"){
                if(await Db.HemoInsurance.IgnoreQueryFilters().AnyAsync(x=>x.OrgLocationGUID==a.OrgLocationGUID&&x.Name==s,ct))throw new ServiceExeption("عنوان بیمه تکراری است.");
                var x=new HemoInsurance{OrgLocationGUID=a.OrgLocationGUID,Name=s};Db.HemoInsurance.Add(x);return x.GUID;
            }
            if(await Db.HemoSupplySource.IgnoreQueryFilters().AnyAsync(x=>x.OrgLocationGUID==a.OrgLocationGUID&&x.Name==s,ct))throw new ServiceExeption("عنوان منبع تأمین تکراری است.");
            var supply=new HemoSupplySource{OrgLocationGUID=a.OrgLocationGUID,Name=s};Db.HemoSupplySource.Add(supply);return supply.GUID;
        },ct);
    }
    public async Task Handle(ReferenceCatalogEditCommand r,CancellationToken ct)
    {
        var a=await MasterDataAccess.Require(roles,auth,"post","/ReferenceCatalogEdit",ct);Kind(r.Kind);var s=Label(r.Kind,r.Name);
        await Write(async()=>{
            if(r.Kind=="AdmissionAlert"){
                if(!r.Active)throw new ServiceExeption("غیرفعال‌سازی هشدار بالینی پایه مجاز نیست.");
                var x=await Db.HemoAdmissionAlert.SingleOrDefaultAsync(x=>x.OrgLocationGUID==a.OrgLocationGUID&&x.GUID==r.Guid,ct)??throw new ServiceExeption("تعریف هشدار یافت نشد.");
                Version(x.Version,r.Version);x.Name=s;x.Active=true;
            }else if(r.Kind=="AdmissionType"){
                var x=await Db.HemoAdmissionType.SingleOrDefaultAsync(x=>x.OrgLocationGUID==a.OrgLocationGUID&&x.GUID==r.Guid,ct)??throw new ServiceExeption("نوع پذیرش یافت نشد.");
                Version(x.Version,r.Version);
                if(await Db.HemoAdmissionType.IgnoreQueryFilters().AnyAsync(y=>y.OrgLocationGUID==a.OrgLocationGUID&&y.GUID!=r.Guid&&y.Name==s,ct))throw new ServiceExeption("نوع پذیرش تکراری است.");
                x.Name=s;x.Active=r.Active;
            }else if(r.Kind=="Insurance"){
                var x=await Db.HemoInsurance.SingleOrDefaultAsync(x=>x.OrgLocationGUID==a.OrgLocationGUID&&x.GUID==r.Guid,ct)??throw new ServiceExeption("بیمه یافت نشد.");
                Version(x.Version,r.Version);
                if(await Db.HemoInsurance.IgnoreQueryFilters().AnyAsync(y=>y.OrgLocationGUID==a.OrgLocationGUID&&y.GUID!=r.Guid&&y.Name==s,ct))throw new ServiceExeption("عنوان بیمه تکراری است.");
                x.Name=s;x.Active=r.Active;
            }else{
                var x=await Db.HemoSupplySource.SingleOrDefaultAsync(x=>x.OrgLocationGUID==a.OrgLocationGUID&&x.GUID==r.Guid,ct)??throw new ServiceExeption("منبع تأمین یافت نشد.");
                Version(x.Version,r.Version);
                if(await Db.HemoSupplySource.IgnoreQueryFilters().AnyAsync(y=>y.OrgLocationGUID==a.OrgLocationGUID&&y.GUID!=r.Guid&&y.Name==s,ct))throw new ServiceExeption("عنوان منبع تأمین تکراری است.");
                x.Name=s;x.Active=r.Active;
            }
            return true;
        },ct);
    }
}
