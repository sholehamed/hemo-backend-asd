using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace Infrastructure.Data.Configurations;
public class HemoWardConfiguration : IEntityTypeConfiguration<HemoWard>
{
    public void Configure(EntityTypeBuilder<HemoWard> builder)
    {
        builder.ToTable("HemoWard");
        builder.HasKey(x=>x.GUID);
        builder.HasQueryFilter(x=>!x.IsDelete);
        builder.Property(x=>x.ConvertID).IsUnicode().HasMaxLength(256);
        builder.Property(x=>x.CreatedByIP).IsUnicode().HasMaxLength(256).IsRequired();
        builder.Property(x=>x.LastModifiedByIP).IsUnicode().HasMaxLength(256).IsRequired();
        builder.Property(x=>x.DeletedByIP).IsUnicode().HasMaxLength(256);
        builder.Property(x=>x.Name).IsUnicode().HasMaxLength(100).IsRequired();
        builder.Property(x=>x.Code).HasMaxLength(16).IsUnicode(false);
        builder.HasIndex(x=>new {x.OrgLocationGUID,x.Code}).IsUnique().HasFilter("[Code] IS NOT NULL");
        builder.Property(x=>x.Version).IsRowVersion();
        builder.HasAlternateKey(x=>new {x.OrgLocationGUID,x.GUID});
        builder.HasIndex(x=>new {x.OrgLocationGUID,x.Name}).IsUnique();
        builder.HasOne(x=>x.OrgLocation).WithMany().HasForeignKey(x=>x.OrgLocationGUID).OnDelete(DeleteBehavior.Restrict);
    }
}
