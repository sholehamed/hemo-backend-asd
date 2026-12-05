using Domain.Attributes;
namespace Domain.Entities;
[ClassName("هشدار پذیرش")]
public class HemoAdmissionAlert : AuditedEntity
{
    public Guid OrgLocationGUID { get; set; }
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
    public bool Active { get; set; } = true;
    public byte[] Version { get; set; } = Array.Empty<byte>();
    public virtual OrgLocation OrgLocation { get; set; } = null!;
}
