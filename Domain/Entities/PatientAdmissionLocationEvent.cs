using Domain.Attributes;
namespace Domain.Entities;
[ClassName("تاریخچه محل بستری")]
public class PatientAdmissionLocationEvent : AuditedEntity
{
    public Guid PatientAdmissionGUID { get; set; }
    public Guid? PreviousBedGUID { get; set; }
    public string? PreviousWard { get; set; }
    public string? PreviousRoomName { get; set; }
    public string? PreviousBedNumber { get; set; }
    public Guid? BedGUID { get; set; }
    public string Ward { get; set; } = "";
    public string? RoomName { get; set; }
    public string BedNumber { get; set; } = "";
    public string Action { get; set; } = "";
    public Guid ActorUserGUID { get; set; }
    public Guid ActorRoleGUID { get; set; }
    public DateTime OccurredAt { get; set; }
    public virtual PatientAdmission PatientAdmission { get; set; } = null!;
}
