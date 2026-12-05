using Infrastructure.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace Infrastructure.SQLServer;
[DbContext(typeof(ApplicationDbContext))]
[Migration("20261206020000_AddHemoAdmissionTypes")]
public partial class AddHemoAdmissionTypes : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(name:"HemoAdmissionType",columns:table=>new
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
            table.PrimaryKey("PK_HemoAdmissionType",x=>x.GUID);
            table.UniqueConstraint("AK_HemoAdmissionType_OrgLocationGUID_GUID",x=>new{x.OrgLocationGUID,x.GUID});
            table.ForeignKey("FK_HemoAdmissionType_OrgLocation_OrgLocationGUID",x=>x.OrgLocationGUID,"OrgLocation","GUID",onDelete:ReferentialAction.Restrict);
        });
        migrationBuilder.CreateIndex("IX_HemoAdmissionType_OrgLocationGUID_Name","HemoAdmissionType",new[]{"OrgLocationGUID","Name"},unique:true);

        migrationBuilder.AddColumn<Guid>("AdmissionTypeGUID","PatientAdmission",type:"uniqueidentifier",nullable:true);
        migrationBuilder.AddColumn<string>("AdmissionTypeName","PatientAdmission",type:"nvarchar(100)",maxLength:100,nullable:true);
        migrationBuilder.CreateIndex("IX_PatientAdmission_OrgLocationGUID_AdmissionTypeGUID","PatientAdmission",new[]{"OrgLocationGUID","AdmissionTypeGUID"});
        migrationBuilder.AddForeignKey(name:"FK_PatientAdmission_HemoAdmissionType_OrgLocationGUID_AdmissionTypeGUID",table:"PatientAdmission",columns:new[]{"OrgLocationGUID","AdmissionTypeGUID"},principalTable:"HemoAdmissionType",principalColumns:new[]{"OrgLocationGUID","GUID"},onDelete:ReferentialAction.Restrict);
    }
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM [PatientAdmission] WHERE [AdmissionTypeGUID] IS NOT NULL) THROW 51000, 'Cannot downgrade linked admission types without preserving snapshots.', 1;");
        migrationBuilder.DropForeignKey("FK_PatientAdmission_HemoAdmissionType_OrgLocationGUID_AdmissionTypeGUID","PatientAdmission");
        migrationBuilder.DropIndex("IX_PatientAdmission_OrgLocationGUID_AdmissionTypeGUID","PatientAdmission");
        migrationBuilder.DropColumn("AdmissionTypeGUID","PatientAdmission");
        migrationBuilder.DropColumn("AdmissionTypeName","PatientAdmission");
        migrationBuilder.DropTable("HemoAdmissionType");
    }
}
