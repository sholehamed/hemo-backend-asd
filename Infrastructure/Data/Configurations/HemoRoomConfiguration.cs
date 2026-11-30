using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace Infrastructure.Data.Configurations;
public class HemoRoomConfiguration : IEntityTypeConfiguration<HemoRoom>
{
    public void Configure(EntityTypeBuilder<HemoRoom> builder)
    {
        builder.ToTable("HemoRoom");
        builder.HasKey(x=>x.GUID);
        builder.HasQueryFilter(x=>!x.IsDelete);
        builder.Property(x=>x.ConvertID).IsUnicode().HasMaxLength(256);
        builder.Property(x=>x.CreatedByIP).IsUnicode().HasMaxLength(256).IsRequired();
        builder.Property(x=>x.LastModifiedByIP).IsUnicode().HasMaxLength(256).IsRequired();
        builder.Property(x=>x.DeletedByIP).IsUnicode().HasMaxLength(256);
        builder.Property(x=>x.Name).IsUnicode().HasMaxLength(64).IsRequired();
        builder.Property(x=>x.Version).IsRowVersion();
        builder.HasAlternateKey(x=>new {x.OrgLocationGUID,x.GUID});
        builder.HasIndex(x=>new {x.OrgLocationGUID,x.WardGUID,x.Name}).IsUnique();
        builder.HasOne(x=>x.OrgLocation).WithMany().HasForeignKey(x=>x.OrgLocationGUID).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x=>x.Ward).WithMany().HasForeignKey(x=>new {x.OrgLocationGUID,x.WardGUID}).HasPrincipalKey(x=>new {x.OrgLocationGUID,x.GUID}).OnDelete(DeleteBehavior.Restrict);
    }
}
