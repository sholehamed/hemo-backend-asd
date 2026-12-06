using Application.Core.MasterData_core;
using Application.Common.Exceptions;
using Application.Common.Utility.Security;

namespace Application.Core.PatientAdmission_core.Commands.CreatePatientAdmission;

public record CreatePatientAdmissionCommand : IRequest<Guid>
{
    public string IdentificationType { get; init; } = "NationalId";
    public string IdentificationNumber { get; init; } = "";
    public string FirstName { get; init; } = "";
    public string LastName { get; init; } = "";
    public string? FatherName { get; init; }
    public DateTime? BirthDate { get; init; }
    public string Gender { get; init; } = "Unknown";
    public string? Mobile { get; init; }
    public string HisNumber { get; init; } = "";
    public bool UseCatalog { get; init; }
    public string Ward { get; init; } = "";
    public string BedNumber { get; init; } = "";
    public Guid? BedGuid { get; init; }
    public string Physician { get; init; } = "";
    public Guid? PhysicianUserGuid { get; init; }
    public string AdmissionType { get; init; } = "Inpatient";
    public Guid? AdmissionTypeGuid { get; init; }
    public string? Diagnosis { get; init; }
    public string? Insurance { get; init; }
    public Guid? InsuranceGuid { get; init; }
    public string? BloodGroup { get; init; }
    public string TransfusionHistory { get; init; } = "Unknown";
    public bool Allergy { get; init; }
    public bool Leukoreduced { get; init; }
    public bool Irradiated { get; init; }
    public bool Alloantibody { get; init; }
    public string? Notes { get; init; }
}

public class CreatePatientAdmissionCommandHandler(PatientService patients, PatientAdmissionService admissions, UserRoleService roles, AuthService auth) : IRequestHandler<CreatePatientAdmissionCommand, Guid>
{
    public async Task<Guid> Handle(CreatePatientAdmissionCommand r, CancellationToken ct)
    {
        var scope = await AdmissionScope.GetAsync(roles,auth,"post","/Identity/PatientAdmission",ct);
        var identity = r.IdentificationType == "Unknown" ? "UNK-" + Guid.NewGuid().ToString("N").ToUpperInvariant() : AdmissionRules.NormalizeIdentity(r.IdentificationNumber);
        var number = AdmissionRules.NormalizeIdentity(r.HisNumber??"");
        var automatic=string.IsNullOrWhiteSpace(number);
        if(r.UseCatalog)
        {
            if(!automatic||!r.BedGuid.HasValue||!r.PhysicianUserGuid.HasValue||!r.AdmissionTypeGuid.HasValue)
                throw new ServiceExeption("در پذیرش مبتنی بر اطلاعات پایه، تخت، پزشک و نوع پذیرش را انتخاب کنید؛ شماره پرونده توسط سرور صادر می‌شود.");
            if(!r.InsuranceGuid.HasValue&&!string.IsNullOrWhiteSpace(r.Insurance))
                throw new ServiceExeption("پوشش بیمه را از اطلاعات پایه انتخاب کنید یا خالی بگذارید.");
        }
        if(r.PhysicianUserGuid.HasValue&&!await MasterDataAccess.Can(roles,scope,"post","/PhysicianLookup",ct))throw new ForbiddenAccessException();
        var physician = r.PhysicianUserGuid.HasValue
            ? await PhysicianDirectory.ResolveName(roles.db,scope.OrgLocationGUID,r.PhysicianUserGuid.Value,ct)
            : r.Physician.Trim();
        CareBedChoice? bed=null;
        if(r.BedGuid.HasValue)
        {
            if(!await MasterDataAccess.Can(roles,scope,"post","/CareBedLookup",ct))throw new ForbiddenAccessException();
            bed=await CareLocationDirectory.Resolve(roles.db,scope.OrgLocationGUID,r.BedGuid.Value,ct);
        }
        var insurance=r.Insurance;
        if(r.InsuranceGuid.HasValue)
        {
            if(!await MasterDataAccess.Can(roles,scope,"post","/InsuranceLookup",ct))throw new ForbiddenAccessException();
            insurance=await ReferenceDirectory.Insurance(roles.db,scope.OrgLocationGUID,r.InsuranceGuid.Value,ct);
        }
        HemoAdmissionType? admissionType=null;
        if(r.AdmissionTypeGuid.HasValue)
        {
            if(!await MasterDataAccess.Can(roles,scope,"post","/AdmissionTypeLookup",ct))throw new ForbiddenAccessException();
            admissionType=await roles.db.HemoAdmissionType.AsNoTracking().SingleOrDefaultAsync(x=>x.OrgLocationGUID==scope.OrgLocationGUID&&x.GUID==r.AdmissionTypeGuid.Value&&x.Active,ct)
                ??throw new ServiceExeption("نوع پذیرش فعال در مرکز جاری یافت نشد.");
        }
        var admittedAt=DateTime.UtcNow;
        if(automatic&&bed==null)throw new ServiceExeption("برای تولید شماره پرونده، تخت را از اطلاعات پایه انتخاب کنید.");
        await using var tx=automatic?await ((DbContext)roles.db).Database.BeginTransactionAsync(ct):null;
        if(automatic)
        {
            try{number=await ClinicalCaseNumber.Allocate(roles.db,scope.OrgLocationGUID,bed!.WardGuid,admittedAt,ct);}
            catch(System.Data.Common.DbException){throw new ServiceExeption("تولید شماره پرونده انجام نشد؛ دوباره تلاش کنید.");}
        }
        if(await admissions.Table.IgnoreQueryFilters().AnyAsync(x=>x.OrgLocationGUID==scope.OrgLocationGUID&&x.HISNumber==number,ct))
            throw new ServiceExeption("شماره پرونده در این مرکز قبلاً ثبت شده است.");
        var patient = await patients.Table.SingleOrDefaultAsync(x=>x.OrgLocationGUID==scope.OrgLocationGUID && x.IdentificationType==r.IdentificationType && x.IdentificationNumber==identity,ct);
        var firstName = string.IsNullOrWhiteSpace(r.FirstName) ? "مجهول" : r.FirstName.Trim();
        var lastName = string.IsNullOrWhiteSpace(r.LastName) ? "الهویه" : r.LastName.Trim();
        if(patient == null)
        {
            patient = new Patient { OrgLocationGUID=scope.OrgLocationGUID, IdentificationType=r.IdentificationType, IdentificationNumber=identity, FirstName=firstName, LastName=lastName, FatherName=r.FatherName, BirthDate=r.BirthDate, Gender=r.Gender, Mobile=r.Mobile };
            patients.Table.Add(patient);
        }
        else if(patient.FirstName!=firstName || patient.LastName!=lastName || patient.BirthDate?.Date!=r.BirthDate?.Date)
            throw new ServiceExeption("مشخصات با پرونده موجود یکسان نیست؛ ابتدا پرونده را بررسی کنید.");
        var a = new PatientAdmission { PatientGUID=patient.GUID, OrgLocationGUID=scope.OrgLocationGUID, HISNumber=number, Ward=bed?.Ward??r.Ward.Trim(), BedNumber=bed?.BedNumber??r.BedNumber.Trim(), BedGUID=bed?.BedGuid, RoomName=bed?.RoomName, Physician=physician, PhysicianUserGUID=r.PhysicianUserGuid, AdmissionType=admissionType?.Category??r.AdmissionType,AdmissionTypeGUID=admissionType?.GUID,AdmissionTypeName=admissionType?.Name, Diagnosis=r.Diagnosis, Insurance=insurance,InsuranceGUID=r.InsuranceGuid, BloodGroup=string.IsNullOrWhiteSpace(r.BloodGroup)?null:r.BloodGroup, TransfusionHistory=r.TransfusionHistory, Allergy=r.Allergy, Leukoreduced=r.Leukoreduced, Irradiated=r.Irradiated, Alloantibody=r.Alloantibody, Notes=r.Notes, AdmittedAt=admittedAt, WristbandCode="HEMO-"+Guid.NewGuid().ToString("N").ToUpperInvariant() };
        admissions.Table.Add(a);
        AdmissionLocationSnapshot.Record(admissions.db,a,scope,null);
        try { await admissions.SaveChangesAsync(ct); if(tx!=null)await tx.CommitAsync(ct); }
        catch (DbUpdateException) { throw new ServiceExeption("ثبت پرونده انجام نشد؛ احتمال ثبت همزمان یا تکراری وجود دارد. دوباره بررسی کنید."); }
        return a.GUID;
    }
}
