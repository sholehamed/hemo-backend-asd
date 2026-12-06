using Application.Common.Exceptions;
using Application.Common.Models;
using Application.Common.Utility.Security;
using Application.Core.PatientAdmission_core;

namespace Application.Core.MasterData_core;

public record CareLocationRow(Guid Guid,string Name,Guid? ParentGuid,string? ParentName,bool Active,bool Selectable,byte[] Version,string? Code=null);
public record CareBedChoice(Guid BedGuid,string BedNumber,Guid RoomGuid,string RoomName,Guid WardGuid,string Ward,string? WardCode=null);
public record CareParentChoice(Guid Guid,string Name);
public sealed class CareBedLookupPage(PaginatedList<CareBedChoice> page,int pageSize,string? facilityName,IReadOnlyCollection<CareParentChoice>? wards,IReadOnlyCollection<CareParentChoice>? rooms)
    : PaginatedList<CareBedChoice>(page.Data,page.TotalCount,page.PageNumber,pageSize)
{
    public string? FacilityName { get; }=facilityName;
    public IReadOnlyCollection<CareParentChoice>? Wards { get; }=wards;
    public IReadOnlyCollection<CareParentChoice>? Rooms { get; }=rooms;
}
public record CareLocationListQuery(string Kind,string? Search=null,Guid? ParentGuid=null,bool? Active=null,int PageNumber=1,int PageSize=20):IRequest<PaginatedList<CareLocationRow>>;
public record CareBedLookupQuery(string? Search=null,Guid? WardGuid=null,Guid? RoomGuid=null,int PageNumber=1,int PageSize=20,bool IncludeHierarchy=false):IRequest<CareBedLookupPage>;
public record CareLocationCreateCommand(string Kind,string Name,Guid? ParentGuid=null,string? Code=null):IRequest<Guid>;
public record CareLocationEditCommand(string Kind,Guid Guid,string Name,bool Active,byte[] Version,string? Code=null):IRequest;

internal static class CareLocationDirectory
{
    internal static IQueryable<HemoBed> Selectable(IApplicationDbContext db,Guid org)=>db.HemoBed.AsNoTracking().Where(b=>b.OrgLocationGUID==org&&b.Active&&b.Room.Active&&b.Room.Ward.Active);
    internal static async Task<CareBedChoice> Resolve(IApplicationDbContext db,Guid org,Guid bed,CancellationToken ct)
        =>await Selectable(db,org).Where(b=>b.GUID==bed)
            .Select(b=>new CareBedChoice(b.GUID,b.Number,b.RoomGUID,b.Room.Name,b.Room.WardGUID,b.Room.Ward.Name,b.Room.Ward.Code)).SingleOrDefaultAsync(ct)
            ??throw new ServiceExeption("تخت فعال در بخش و اتاق فعال مرکز جاری یافت نشد.");
}

public class CareLocationHandler(UserRoleService roles,AuthService auth):
    IRequestHandler<CareLocationListQuery,PaginatedList<CareLocationRow>>,
    IRequestHandler<CareBedLookupQuery,CareBedLookupPage>,
    IRequestHandler<CareLocationCreateCommand,Guid>,
    IRequestHandler<CareLocationEditCommand>
{
    private IApplicationDbContext Db=>roles.db;
    private static void Kind(string kind)
    {
        if(kind is not ("Ward" or "Room" or "Bed"))throw new ServiceExeption("نوع محل بستری معتبر نیست.");
    }
    private static string? WardCode(string? value)
    {
        if(value==null)return null;
        var code=value.Trim().ToUpperInvariant();
        if(code.Length is <1 or >16 || code.Any(c=>!(c is >= 'A' and <= 'Z' or >= '0' and <= '9')))
            throw new ServiceExeption("کد بخش باید ۱ تا ۱۶ حرف لاتین یا رقم باشد.");
        return code;
    }
    private static string Label(string kind,string? name)
    {
        var n=name?.Trim()??"";
        if(n.Length==0||n.Length>(kind=="Ward"?100:64))throw new ServiceExeption("نام یا شماره محل بستری معتبر نیست.");
        return n;
    }
    private static void Version(byte[] current,byte[] submitted)
    {
        if(submitted?.Length!=8||!current.SequenceEqual(submitted))throw new ServiceExeption("نسخه محل بستری تغییر کرده است؛ دوباره بارگذاری کنید.");
    }
    private static async Task<PaginatedList<R>> Page<T,R>(IQueryable<T> q,Func<T,R> map,int number,int size,CancellationToken ct)
    {
        var page=Math.Clamp(number,1,100000);var limit=Math.Clamp(size,1,100);
        var count=await q.CountAsync(ct);var data=await q.Skip((page-1)*limit).Take(limit).ToListAsync(ct);
        return new PaginatedList<R>(data.Select(map).ToList(),count,page,limit);
    }
    public async Task<PaginatedList<CareLocationRow>> Handle(CareLocationListQuery r,CancellationToken ct)
    {
        var a=await MasterDataAccess.Require(roles,auth,"post","/CareLocationList",ct);
        var org=a.OrgLocationGUID;var search=r.Search?.Trim()??"";
        if(r.Kind=="Facility")
        {
            if(r.ParentGuid.HasValue)throw new ServiceExeption("مرکز والد قابل انتخاب ندارد.");
            var q=Db.OrgLocation.AsNoTracking().Where(x=>x.GUID==org);
            if(r.Active==false)q=q.Where(x=>false);
            if(search.Length>0)q=q.Where(x=>x.Name.Contains(search));
            return await Page(q.OrderBy(x=>x.GUID).Select(x=>new{x.GUID,x.Name,x.Gkey}),x=>new CareLocationRow(x.GUID,x.Name,null,null,true,true,Array.Empty<byte>(),x.Gkey.ToString(System.Globalization.CultureInfo.InvariantCulture)),r.PageNumber,r.PageSize,ct);
        }
        Kind(r.Kind);
        if(r.Kind=="Ward")
        {
            if(r.ParentGuid.HasValue)throw new ServiceExeption("بخش والد ندارد.");
            var q=Db.HemoWard.AsNoTracking().Where(x=>x.OrgLocationGUID==org);
            if(r.Active.HasValue)q=q.Where(x=>x.Active==r.Active.Value);
            if(search.Length>0)q=q.Where(x=>x.Name.Contains(search)||(x.Code!=null&&x.Code.Contains(search)));
            return await Page(q.OrderBy(x=>x.Name).ThenBy(x=>x.GUID).Select(x=>new{x.GUID,x.Name,x.Active,x.Version,x.Code}),
                x=>new CareLocationRow(x.GUID,x.Name,null,null,x.Active,x.Active,x.Version,x.Code),r.PageNumber,r.PageSize,ct);
        }
        if(r.Kind=="Room")
        {
            var q=Db.HemoRoom.AsNoTracking().Where(x=>x.OrgLocationGUID==org);
            if(r.ParentGuid.HasValue)q=q.Where(x=>x.WardGUID==r.ParentGuid.Value);
            if(r.Active.HasValue)q=q.Where(x=>x.Active==r.Active.Value);
            if(search.Length>0)q=q.Where(x=>x.Name.Contains(search)||x.Ward.Name.Contains(search));
            return await Page(q.OrderBy(x=>x.Ward.Name).ThenBy(x=>x.Name).ThenBy(x=>x.GUID).Select(x=>new{x.GUID,x.Name,x.WardGUID,Parent=x.Ward.Name,x.Active,Selectable=x.Active&&x.Ward.Active,x.Version}),
                x=>new CareLocationRow(x.GUID,x.Name,x.WardGUID,x.Parent,x.Active,x.Selectable,x.Version),r.PageNumber,r.PageSize,ct);
        }
        else
        {
            var q=Db.HemoBed.AsNoTracking().Where(x=>x.OrgLocationGUID==org);
            if(r.ParentGuid.HasValue)q=q.Where(x=>x.RoomGUID==r.ParentGuid.Value);
            if(r.Active.HasValue)q=q.Where(x=>x.Active==r.Active.Value);
            if(search.Length>0)q=q.Where(x=>x.Number.Contains(search)||x.Room.Name.Contains(search)||x.Room.Ward.Name.Contains(search));
            return await Page(q.OrderBy(x=>x.Room.Ward.Name).ThenBy(x=>x.Room.Name).ThenBy(x=>x.Number).ThenBy(x=>x.GUID).Select(x=>new{x.GUID,x.Number,x.RoomGUID,Parent=x.Room.Ward.Name+" / "+x.Room.Name,x.Active,Selectable=x.Active&&x.Room.Active&&x.Room.Ward.Active,x.Version}),
                x=>new CareLocationRow(x.GUID,x.Number,x.RoomGUID,x.Parent,x.Active,x.Selectable,x.Version),r.PageNumber,r.PageSize,ct);
        }
    }
    public async Task<CareBedLookupPage> Handle(CareBedLookupQuery r,CancellationToken ct)
    {
        var a=await MasterDataAccess.Require(roles,auth,"post","/CareBedLookup",ct);
        var q=CareLocationDirectory.Selectable(Db,a.OrgLocationGUID);
        string? facility=null;
        List<CareParentChoice>? wards=null,rooms=null;
        if(r.IncludeHierarchy)
        {
            facility=await Db.OrgLocation.AsNoTracking().Where(x=>x.GUID==a.OrgLocationGUID).Select(x=>x.Name).SingleOrDefaultAsync(ct);
            var wardRows=await q.Select(x=>new {Guid=x.Room.WardGUID,Name=x.Room.Ward.Name}).Distinct().OrderBy(x=>x.Name).ThenBy(x=>x.Guid).ToListAsync(ct);
            wards=wardRows.Select(x=>new CareParentChoice(x.Guid,x.Name)).ToList();
            rooms=new List<CareParentChoice>();
            if(r.WardGuid.HasValue)
            {
                var roomRows=await q.Where(x=>x.Room.WardGUID==r.WardGuid.Value).Select(x=>new {Guid=x.RoomGUID,Name=x.Room.Name}).Distinct().OrderBy(x=>x.Name).ThenBy(x=>x.Guid).ToListAsync(ct);
                rooms=roomRows.Select(x=>new CareParentChoice(x.Guid,x.Name)).ToList();
            }
        }
        if(r.WardGuid.HasValue)q=q.Where(x=>x.Room.WardGUID==r.WardGuid.Value);
        if(r.RoomGuid.HasValue)q=q.Where(x=>x.RoomGUID==r.RoomGuid.Value);
        var s=r.Search?.Trim()??"";if(s.Length>0)q=q.Where(x=>x.Number.Contains(s)||x.Room.Name.Contains(s)||x.Room.Ward.Name.Contains(s));
        var page=await Page(q.OrderBy(x=>x.Room.Ward.Name).ThenBy(x=>x.Room.Name).ThenBy(x=>x.Number).ThenBy(x=>x.GUID)
            .Select(x=>new{x.GUID,x.Number,x.RoomGUID,RoomName=x.Room.Name,x.Room.WardGUID,Ward=x.Room.Ward.Name,WardCode=x.Room.Ward.Code}),
            x=>new CareBedChoice(x.GUID,x.Number,x.RoomGUID,x.RoomName,x.WardGUID,x.Ward,x.WardCode),r.PageNumber,r.PageSize,ct);
        return new CareBedLookupPage(page,Math.Clamp(r.PageSize,1,100),facility,wards,rooms);
    }
    private async Task ActiveWard(Guid org,Guid parent,CancellationToken ct)
    {
        if(!await Db.HemoWard.AnyAsync(x=>x.OrgLocationGUID==org&&x.GUID==parent&&x.Active,ct))throw new ServiceExeption("بخش فعال در مرکز جاری یافت نشد.");
    }
    private async Task ActiveRoom(Guid org,Guid parent,CancellationToken ct)
    {
        if(!await Db.HemoRoom.AnyAsync(x=>x.OrgLocationGUID==org&&x.GUID==parent&&x.Active&&x.Ward.Active,ct))throw new ServiceExeption("اتاق فعال در بخش فعال مرکز جاری یافت نشد.");
    }
    private async Task<T> Write<T>(Func<Task<T>> work,CancellationToken ct)
    {
        try
        {
            await using var tx=await ((DbContext)Db).Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable,ct);
            var result=await work();await Db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return result;
        }
        catch(Exception e)when(e is DbUpdateException or System.Data.Common.DbException)
        {throw new ServiceExeption("ثبت محل بستری انجام نشد؛ تکرار نام/شماره یا تغییر همزمان را بررسی کنید.");}
    }
    public async Task<Guid> Handle(CareLocationCreateCommand r,CancellationToken ct)
    {
        var a=await MasterDataAccess.Require(roles,auth,"post","/CareLocationCreate",ct);Kind(r.Kind);
        if(r.Kind!="Ward"&&r.Code!=null)throw new ServiceExeption("کد فقط برای بخش قابل ثبت است.");
        var n=Label(r.Kind,r.Name);var org=a.OrgLocationGUID;
        return await Write(async()=>{
            if(r.Kind=="Ward")
            {
                if(r.ParentGuid.HasValue)throw new ServiceExeption("بخش والد ندارد.");
                if(await Db.HemoWard.IgnoreQueryFilters().AnyAsync(x=>x.OrgLocationGUID==org&&x.Name==n,ct))throw new ServiceExeption("نام بخش تکراری است.");
                var code=WardCode(r.Code);
                if(code!=null&&await Db.HemoWard.IgnoreQueryFilters().AnyAsync(x=>x.OrgLocationGUID==org&&x.Code==code,ct))throw new ServiceExeption("کد بخش تکراری است.");
                var w=new HemoWard{OrgLocationGUID=org,Name=n,Code=code};Db.HemoWard.Add(w);return w.GUID;
            }
            if(!r.ParentGuid.HasValue||r.ParentGuid==Guid.Empty)throw new ServiceExeption("انتخاب والد الزامی است.");
            var parent=r.ParentGuid.Value;
            if(r.Kind=="Room")
            {
                await ActiveWard(org,parent,ct);
                if(await Db.HemoRoom.IgnoreQueryFilters().AnyAsync(x=>x.OrgLocationGUID==org&&x.WardGUID==parent&&x.Name==n,ct))throw new ServiceExeption("نام اتاق در بخش تکراری است.");
                var room=new HemoRoom{OrgLocationGUID=org,WardGUID=parent,Name=n};Db.HemoRoom.Add(room);return room.GUID;
            }
            await ActiveRoom(org,parent,ct);
            if(await Db.HemoBed.IgnoreQueryFilters().AnyAsync(x=>x.OrgLocationGUID==org&&x.RoomGUID==parent&&x.Number==n,ct))throw new ServiceExeption("شماره تخت در اتاق تکراری است.");
            var bed=new HemoBed{OrgLocationGUID=org,RoomGUID=parent,Number=n};Db.HemoBed.Add(bed);return bed.GUID;
        },ct);
    }
    public async Task Handle(CareLocationEditCommand r,CancellationToken ct)
    {
        var a=await MasterDataAccess.Require(roles,auth,"post","/CareLocationEdit",ct);Kind(r.Kind);
        if(r.Kind!="Ward"&&r.Code!=null)throw new ServiceExeption("کد فقط برای بخش قابل ثبت است.");
        var n=Label(r.Kind,r.Name);var org=a.OrgLocationGUID;
        await Write(async()=>{
            if(r.Kind=="Ward")
            {
                var w=await Db.HemoWard.SingleOrDefaultAsync(x=>x.OrgLocationGUID==org&&x.GUID==r.Guid,ct)??throw new ServiceExeption("بخش یافت نشد.");
                Version(w.Version,r.Version);
                if(await Db.HemoWard.IgnoreQueryFilters().AnyAsync(x=>x.OrgLocationGUID==org&&x.GUID!=r.Guid&&x.Name==n,ct))throw new ServiceExeption("نام بخش تکراری است.");
                var code=WardCode(r.Code);
                if(code!=null)
                {
                    if(w.Code!=null&&w.Code!=code)throw new ServiceExeption("کد ثبت‌شده بخش قابل تغییر نیست.");
                    if(await Db.HemoWard.IgnoreQueryFilters().AnyAsync(x=>x.OrgLocationGUID==org&&x.GUID!=r.Guid&&x.Code==code,ct))throw new ServiceExeption("کد بخش تکراری است.");
                    w.Code=code;
                }
                w.Name=n;w.Active=r.Active;
            }
            else if(r.Kind=="Room")
            {
                var room=await Db.HemoRoom.SingleOrDefaultAsync(x=>x.OrgLocationGUID==org&&x.GUID==r.Guid,ct)??throw new ServiceExeption("اتاق یافت نشد.");
                Version(room.Version,r.Version);if(r.Active)await ActiveWard(org,room.WardGUID,ct);
                if(await Db.HemoRoom.IgnoreQueryFilters().AnyAsync(x=>x.OrgLocationGUID==org&&x.GUID!=r.Guid&&x.WardGUID==room.WardGUID&&x.Name==n,ct))throw new ServiceExeption("نام اتاق در بخش تکراری است.");
                room.Name=n;room.Active=r.Active;
            }
            else
            {
                var bed=await Db.HemoBed.SingleOrDefaultAsync(x=>x.OrgLocationGUID==org&&x.GUID==r.Guid,ct)??throw new ServiceExeption("تخت یافت نشد.");
                Version(bed.Version,r.Version);if(r.Active)await ActiveRoom(org,bed.RoomGUID,ct);
                if(await Db.HemoBed.IgnoreQueryFilters().AnyAsync(x=>x.OrgLocationGUID==org&&x.GUID!=r.Guid&&x.RoomGUID==bed.RoomGUID&&x.Number==n,ct))throw new ServiceExeption("شماره تخت در اتاق تکراری است.");
                bed.Number=n;bed.Active=r.Active;
            }
            return true;
        },ct);
    }
}
