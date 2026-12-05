using Infrastructure.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace Infrastructure.SQLServer;
[DbContext(typeof(ApplicationDbContext))]
[Migration("20261206030000_AddHemoAdmissionAlerts")]
public partial class AddHemoAdmissionAlerts : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(name:"HemoAdmissionAlert",columns:table=>new
        {
            GUID = table.Column<Guid>(type:"uniqueidentifier",nullable:false),
            Created = table.Column<DateTime>(type:"datetime2",nullable:false),
            ConvertID = table.Column<string>(type:"nvarchar(256)",maxLength:256,nullable:true),
            CreatedBy = table.Column<Guid>(type:"uniqueidentifier",nullable:false),
            CreatedByIP = table.Column<string>(type:"nvarchar(256)",maxLength:256,nullable:false),
            LastModified = table.Column<DateTime>(type:"datetime2",nullable:false),
            LastModifiedBy = table.Column<Guid>(type:"uniqueidentifier",nullable:false),
            LastModifiedByIP = table.Column<string>(type:"nvarchar(256)",maxLength:256,nullable:false),
            Deleted = table.Column<DateTime>(type:"datetime2",nullable:true),
            DeletedBy = table.Column<Guid>(type:"uniqueidentifier",nullable:true),
            DeletedByIP = table.Column<string>(type:"nvarchar(256)",maxLength:256,nullable:true),
            IsDelete = table.Column<bool>(type:"bit",nullable:false),
            OrgLocationGUID = table.Column<Guid>(type:"uniqueidentifier",nullable:false),
            Name = table.Column<string>(type:"nvarchar(100)",maxLength:100,nullable:false),
            Category = table.Column<string>(type:"nvarchar(32)",maxLength:32,nullable:false),
            Active = table.Column<bool>(type:"bit",nullable:false),
            Version = table.Column<byte[]>(type:"rowversion",rowVersion:true,nullable:false)
        },constraints:table=>
        {
            table.PrimaryKey("PK_HemoAdmissionAlert",x=>x.GUID);
            table.UniqueConstraint("AK_HemoAdmissionAlert_OrgLocationGUID_GUID",x=>new{x.OrgLocationGUID,x.GUID});
            table.ForeignKey("FK_HemoAdmissionAlert_OrgLocation_OrgLocationGUID",x=>x.OrgLocationGUID,"OrgLocation","GUID",onDelete:ReferentialAction.Restrict);
        });
        migrationBuilder.CreateIndex("IX_HemoAdmissionAlert_OrgLocationGUID_Category","HemoAdmissionAlert",new[]{"OrgLocationGUID","Category"},unique:true);


    }
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("HemoAdmissionAlert");
    }
}
