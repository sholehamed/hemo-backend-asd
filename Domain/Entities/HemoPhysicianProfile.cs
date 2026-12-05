using Domain.Attributes;
namespace Domain.Entities;
[ClassName("پروفایل پزشک مرکز")]
public class HemoPhysicianProfile : AuditedEntity
{
    public Guid OrgLocationGUID { get; set; }
    public Guid UserGUID { get; set; }
    public string MedicalCouncilNumber { get; set; } = "";
    public string? Specialty { get; set; }
    public bool Active { get; set; } = true;
    public byte[] Version { get; set; } = Array.Empty<byte>();
    public virtual OrgLocation OrgLocation { get; set; } = null!;
    public virtual User User { get; set; } = null!;
}
