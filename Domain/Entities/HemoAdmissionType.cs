using Domain.Attributes;
namespace Domain.Entities;
[ClassName("نوع پذیرش")]
public class HemoAdmissionType : AuditedEntity
{
    public Guid OrgLocationGUID { get; set; }
    public string Name { get; set; } = "";
    public string Category { get; set; } = "Inpatient";
    public bool Active { get; set; } = true;
    public byte[] Version { get; set; } = Array.Empty<byte>();
    public virtual OrgLocation OrgLocation { get; set; } = null!;
}
