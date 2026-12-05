using Domain.Attributes;
namespace Domain.Entities;
[ClassName("تخت بخش")]
public class HemoBed : AuditedEntity
{
    public Guid OrgLocationGUID { get; set; }
    public Guid RoomGUID { get; set; }
    public string Number { get; set; } = "";
    public bool Active { get; set; } = true;
    public byte[] Version { get; set; } = Array.Empty<byte>();
    public virtual OrgLocation OrgLocation { get; set; } = null!;
    public virtual HemoRoom Room { get; set; } = null!;
}
