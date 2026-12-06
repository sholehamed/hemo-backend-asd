using Application.Common.Exceptions;
using System.Globalization;
using Microsoft.EntityFrameworkCore;

namespace Application.Core.PatientAdmission_core;

// The allocation lock belongs to the same SQL Server transaction as the admission insert.
// Historical numbers (including soft-deleted admissions) are never rewritten.
public static class ClinicalCaseNumber
{
    public static string Prefix(int hospitalCode,string wardCode,DateTime utc)
    {
        if(hospitalCode<=0||string.IsNullOrEmpty(wardCode)||wardCode.Length>16||
           wardCode.Any(c=>!(c is >= 'A' and <= 'Z' or >= '0' and <= '9')))
            throw new ServiceExeption("کد بیمارستان یا بخش برای تولید شماره پرونده معتبر نیست.");
        var local=TimeZoneInfo.ConvertTimeFromUtc(utc,TimeZoneInfo.FindSystemTimeZoneById("Asia/Tehran"));
        var year=new PersianCalendar().GetYear(local);
        return FormattableString.Invariant($"{hospitalCode}-{wardCode}-{year:D4}-");
    }
    internal static async Task<string> Allocate(IApplicationDbContext db,Guid org,Guid ward,DateTime utc,CancellationToken ct)
    {
        var hospital=await db.OrgLocation.AsNoTracking().Where(x=>x.GUID==org).Select(x=>x.Gkey).SingleAsync(ct);
        var code=await db.HemoWard.AsNoTracking().Where(x=>x.OrgLocationGUID==org&&x.GUID==ward&&x.Active).Select(x=>x.Code).SingleOrDefaultAsync(ct);
        if(string.IsNullOrWhiteSpace(code))throw new ServiceExeption("ابتدا کد بخش بستری را در اطلاعات پایه ثبت کنید.");
        var prefix=Prefix(hospital,code,utc);
        var resource="HEMO:case:"+org.ToString("N")+":"+prefix;
        var database=((DbContext)db).Database;
        if(database.CurrentTransaction==null)throw new InvalidOperationException("Case number allocation requires an active transaction.");
        await database.ExecuteSqlInterpolatedAsync($@"DECLARE @result int;
EXEC @result = sys.sp_getapplock @Resource={resource}, @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=15000;
IF @result < 0 THROW 51001, 'Case number allocation lock unavailable.', 1;",ct);
        var previous=db.PatientAdmission.IgnoreQueryFilters().AsNoTracking()
            .Where(x=>x.OrgLocationGUID==org&&x.HISNumber.StartsWith(prefix)&&x.HISNumber.Length==prefix.Length+6)
            .OrderByDescending(x=>x.HISNumber).Select(x=>x.HISNumber);
        var last=0;
        await foreach(var number in previous.AsAsyncEnumerable().WithCancellation(ct))
        {
            if(int.TryParse(number.AsSpan(prefix.Length),NumberStyles.None,CultureInfo.InvariantCulture,out var parsed))
            {last=parsed;break;}
        }
        if(last>=999999)throw new ServiceExeption("ظرفیت شماره پرونده این بخش در سال جاری تکمیل شده است.");
        return prefix+(last+1).ToString("D6",CultureInfo.InvariantCulture);
    }
}
