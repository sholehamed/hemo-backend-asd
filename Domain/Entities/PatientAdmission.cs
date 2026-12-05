using Domain.Attributes;
namespace Domain.Entities;
[ClassName("پذیرش بیمار")]
public class PatientAdmission : AuditedEntity
{
    public Guid PatientGUID { get; set; }
    public Guid OrgLocationGUID { get; set; }
    public string HISNumber { get; set; } = "";
    public string Ward { get; set; } = "";
    public string BedNumber { get; set; } = ""; // Historical label, never joined for legacy reports.
    public Guid? BedGUID { get; set; }
    public string? RoomName { get; set; }
    public string Physician { get; set; } = ""; // Historical display snapshot.
    public Guid? PhysicianUserGUID { get; set; }
    public string AdmissionType { get; set; } = "Inpatient";
    public Guid? AdmissionTypeGUID { get; set; }
    public string? AdmissionTypeName { get; set; }
    public virtual HemoAdmissionType? AdmissionTypeReference { get; set; }
    public string? Diagnosis { get; set; }
    public string? Insurance { get; set; }
    public string? BloodGroup { get; set; }
    public string TransfusionHistory { get; set; } = "Unknown";
    public bool Allergy { get; set; }
    public bool Leukoreduced { get; set; }
    public bool Irradiated { get; set; }
    public bool Alloantibody { get; set; }
    public string? Notes { get; set; }
    public DateTime AdmittedAt { get; set; }
    public string IdentityStatus { get; set; } = "Pending";
    public DateTime? IdentityReviewedAt { get; set; }
    public string WristbandCode { get; set; } = "";
    public string Status { get; set; } = "Active";
    public DateTime? HistoryReviewedAt { get; set; }
    public int ClearanceChecklist { get; set; }
    public string? ClearanceNotes { get; set; }
    public DateTime? ClearanceReviewedAt { get; set; }
    public byte[] Version { get; set; } = Array.Empty<byte>();
    public virtual HemoBed? Bed { get; set; }
    public virtual User? PhysicianUser { get; set; }
    public virtual Patient Patient { get; set; } = null!;
    public Guid? InsuranceGUID { get; set; }
    public virtual HemoInsurance? InsuranceReference { get; set; }
    public virtual OrgLocation OrgLocation { get; set; } = null!;
    public virtual ICollection<PatientAdmissionReview> Reviews { get; set; } = new List<PatientAdmissionReview>();
}
