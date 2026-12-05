using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace Infrastructure.Data.Configurations;
public class PatientAdmissionLocationEventConfiguration : IEntityTypeConfiguration<PatientAdmissionLocationEvent>
{
    public void Configure(EntityTypeBuilder<PatientAdmissionLocationEvent> builder)
    {
        builder.ToTable("PatientAdmissionLocationEvent");
        builder.HasKey(x=>x.GUID);
        builder.HasQueryFilter(x=>!x.IsDelete);
        builder.Property(x=>x.ConvertID).IsUnicode().HasMaxLength(256);
        builder.Property(x=>x.CreatedByIP).IsUnicode().HasMaxLength(256).IsRequired();
        builder.Property(x=>x.LastModifiedByIP).IsUnicode().HasMaxLength(256).IsRequired();
        builder.Property(x=>x.DeletedByIP).IsUnicode().HasMaxLength(256);
        builder.Property(x=>x.PreviousWard).IsUnicode().HasMaxLength(100);
        builder.Property(x=>x.PreviousRoomName).IsUnicode().HasMaxLength(64);
        builder.Property(x=>x.PreviousBedNumber).IsUnicode().HasMaxLength(64);
        builder.Property(x=>x.Ward).IsUnicode().HasMaxLength(100).IsRequired();
        builder.Property(x=>x.RoomName).IsUnicode().HasMaxLength(64);
        builder.Property(x=>x.BedNumber).IsUnicode().HasMaxLength(64).IsRequired();
        builder.Property(x=>x.Action).IsUnicode().HasMaxLength(24).IsRequired();
        builder.HasIndex(x=>new {x.PatientAdmissionGUID,x.OccurredAt});
        builder.HasOne(x=>x.PatientAdmission).WithMany().HasForeignKey(x=>x.PatientAdmissionGUID).OnDelete(DeleteBehavior.Restrict);
    }
}
