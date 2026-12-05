using Domain.Attributes;
namespace Domain.Entities;
[ClassName("اتاق بخش")]
public class HemoRoom : AuditedEntity
{
    public Guid OrgLocationGUID { get; set; }
    public Guid WardGUID { get; set; }
    public string Name { get; set; } = "";
    public bool Active { get; set; } = true;
    public byte[] Version { get; set; } = Array.Empty<byte>();
    public virtual OrgLocation OrgLocation { get; set; } = null!;
    public virtual HemoWard Ward { get; set; } = null!;
}
