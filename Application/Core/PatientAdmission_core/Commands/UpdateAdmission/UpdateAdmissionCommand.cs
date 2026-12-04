using Application.Core.MasterData_core;
using Application.Common.Exceptions;
using Application.Common.Utility.Security;

namespace Application.Core.PatientAdmission_core.Commands.UpdateAdmission;

public record UpdateAdmissionCommand(Guid Guid,string Ward,string BedNumber,string Physician,string? Diagnosis,string? Insurance,string? Notes,byte[] Version,Guid? PhysicianUserGuid=null,Guid? BedGuid=null,Guid? InsuranceGuid=null) : IRequest;
public class UpdateAdmissionValidator : AbstractValidator<UpdateAdmissionCommand>
{
    public UpdateAdmissionValidator()
    {
        RuleFor(x=>x.Guid).NotEmpty();RuleFor(x=>x.Version).NotEmpty();RuleFor(x=>x.Ward).MaximumLength(100);RuleFor(x=>x.Ward).NotEmpty().When(x=>!x.BedGuid.HasValue);RuleFor(x=>x.BedNumber).MaximumLength(64);RuleFor(x=>x.BedNumber).NotEmpty().When(x=>!x.BedGuid.HasValue);RuleFor(x=>x.BedGuid).Must(x=>!x.HasValue||x.Value!=Guid.Empty);RuleFor(x=>x.Physician).MaximumLength(100);RuleFor(x=>x.Physician).NotEmpty().When(x=>!x.PhysicianUserGuid.HasValue);RuleFor(x=>x.PhysicianUserGuid).Must(x=>!x.HasValue||x.Value!=Guid.Empty);RuleFor(x=>x.Diagnosis).MaximumLength(500);RuleFor(x=>x.Insurance).MaximumLength(100);RuleFor(x=>x.InsuranceGuid).Must(x=>!x.HasValue||x.Value!=Guid.Empty);RuleFor(x=>x.Notes).MaximumLength(2000);
    }
}
public class UpdateAdmissionCommandHandler(PatientAdmissionService admissions,UserRoleService roles,AuthService auth) : IRequestHandler<UpdateAdmissionCommand>
{
    public async Task Handle(UpdateAdmissionCommand r,CancellationToken ct)
    {
        var scope=await AdmissionScope.GetAsync(roles,auth,"put","/Identity/PatientAdmission",ct);
        var a=await admissions.Table.SingleOrDefaultAsync(x=>x.GUID==r.Guid&&x.OrgLocationGUID==scope.OrgLocationGUID,ct)??throw new ServiceExeption("پرونده یافت نشد.");
        if(!a.Version.SequenceEqual(r.Version))throw new ServiceExeption("پرونده تغییر کرده است؛ دوباره بارگذاری کنید.");
        var previousLocation=AdmissionLocationSnapshot.Capture(a);
        CareBedChoice? bed=null;
        if(r.BedGuid.HasValue&&r.BedGuid!=a.BedGUID)
        {
            if(!await MasterDataAccess.Can(roles,scope,"post","/CareBedLookup",ct))throw new ForbiddenAccessException();
            bed=await CareLocationDirectory.Resolve(roles.db,scope.OrgLocationGUID,r.BedGuid.Value,ct);
        }
        string? insurance=null;
        if(r.InsuranceGuid.HasValue&&r.InsuranceGuid!=a.InsuranceGUID)
        {
            if(!await MasterDataAccess.Can(roles,scope,"post","/InsuranceLookup",ct))throw new ForbiddenAccessException();
            insurance=await ReferenceDirectory.Insurance(roles.db,scope.OrgLocationGUID,r.InsuranceGuid.Value,ct);
        }
        // Omitted ID from an old client preserves the link only while the saved name is unchanged.
        if(r.PhysicianUserGuid.HasValue)
        {
            if(r.PhysicianUserGuid!=a.PhysicianUserGUID)
            {
                if(!await MasterDataAccess.Can(roles,scope,"post","/PhysicianLookup",ct))throw new ForbiddenAccessException();
                a.Physician=await PhysicianDirectory.ResolveName(roles.db,scope.OrgLocationGUID,r.PhysicianUserGuid.Value,ct);
                a.PhysicianUserGUID=r.PhysicianUserGuid;
            }
        }
        else if(a.Physician!=r.Physician.Trim())
        {
            a.Physician=r.Physician.Trim();a.PhysicianUserGUID=null;
        }
        if(bed!=null)
        {
            a.Ward=bed.Ward;a.BedNumber=bed.BedNumber;a.BedGUID=bed.BedGuid;a.RoomName=bed.RoomName;
        }
        else if(!r.BedGuid.HasValue&&(a.Ward!=r.Ward.Trim()||a.BedNumber!=r.BedNumber.Trim()))
        {
            a.Ward=r.Ward.Trim();a.BedNumber=r.BedNumber.Trim();a.BedGUID=null;a.RoomName=null;
        }
        // An unchanged reference (or identical old-client labels) preserves the saved snapshot.
        a.Diagnosis=r.Diagnosis;a.Notes=r.Notes;
        if(insurance!=null){a.Insurance=insurance;a.InsuranceGUID=r.InsuranceGuid;}
        else if(!r.InsuranceGuid.HasValue&&a.Insurance!=r.Insurance){a.Insurance=r.Insurance;a.InsuranceGUID=null;}
        a.Status="Active";a.ClearanceChecklist=0;a.ClearanceReviewedAt=null;a.ClearanceNotes=null;
        AdmissionLocationSnapshot.Record(admissions.db,a,scope,previousLocation);
        try{await admissions.SaveChangesAsync(ct);}catch(DbUpdateConcurrencyException){throw new ServiceExeption("پرونده همزمان تغییر کرده است.");}
    }
}
