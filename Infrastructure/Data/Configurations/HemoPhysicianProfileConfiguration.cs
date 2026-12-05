using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace Infrastructure.Data.Configurations;
public class HemoPhysicianProfileConfiguration : IEntityTypeConfiguration<HemoPhysicianProfile>
{
    public void Configure(EntityTypeBuilder<HemoPhysicianProfile> builder)
    {
        builder.ToTable("HemoPhysicianProfile");
        builder.HasKey(x=>x.GUID);
        builder.HasQueryFilter(x=>!x.IsDelete);
        builder.Property(x=>x.ConvertID).IsUnicode().HasMaxLength(256);
        builder.Property(x=>x.CreatedByIP).IsUnicode().HasMaxLength(256).IsRequired();
        builder.Property(x=>x.LastModifiedByIP).IsUnicode().HasMaxLength(256).IsRequired();
        builder.Property(x=>x.DeletedByIP).IsUnicode().HasMaxLength(256);
        builder.Property(x=>x.MedicalCouncilNumber).IsUnicode().HasMaxLength(64).IsRequired();
        builder.Property(x=>x.Specialty).IsUnicode().HasMaxLength(200);
        builder.Property(x=>x.Version).IsRowVersion();
        builder.HasAlternateKey(x=>new {x.OrgLocationGUID,x.UserGUID});
        builder.HasIndex(x=>new {x.OrgLocationGUID,x.MedicalCouncilNumber}).IsUnique();
        builder.HasIndex(x=>x.UserGUID);
        builder.HasOne(x=>x.OrgLocation).WithMany().HasForeignKey(x=>x.OrgLocationGUID).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x=>x.User).WithMany().HasForeignKey(x=>x.UserGUID).OnDelete(DeleteBehavior.Restrict);
    }
}
