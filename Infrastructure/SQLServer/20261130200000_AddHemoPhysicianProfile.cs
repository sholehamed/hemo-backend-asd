using Infrastructure.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace Infrastructure.SQLServer;
[DbContext(typeof(ApplicationDbContext))]
[Migration("20261130200000_AddHemoPhysicianProfile")]
public partial class AddHemoPhysicianProfile : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(name: "HemoPhysicianProfile",columns: table => new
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
            UserGUID = table.Column<Guid>(type:"uniqueidentifier",nullable:false),
            MedicalCouncilNumber = table.Column<string>(type:"nvarchar(64)",maxLength:64,nullable:false),
            Specialty = table.Column<string>(type:"nvarchar(200)",maxLength:200,nullable:true),
            Active = table.Column<bool>(type:"bit",nullable:false),
            Version = table.Column<byte[]>(type:"rowversion",rowVersion:true,nullable:false)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_HemoPhysicianProfile",x=>x.GUID);
            table.UniqueConstraint("AK_HemoPhysicianProfile_OrgLocationGUID_UserGUID",x=>new{x.OrgLocationGUID,x.UserGUID});
            table.ForeignKey("FK_HemoPhysicianProfile_OrgLocation_OrgLocationGUID",x=>x.OrgLocationGUID,"OrgLocation","GUID",onDelete:ReferentialAction.Restrict);
            table.ForeignKey("FK_HemoPhysicianProfile_User_UserGUID",x=>x.UserGUID,"User","GUID",onDelete:ReferentialAction.Restrict);
        });
        migrationBuilder.CreateIndex("IX_HemoPhysicianProfile_UserGUID","HemoPhysicianProfile","UserGUID");
        migrationBuilder.CreateIndex("IX_HemoPhysicianProfile_OrgLocationGUID_MedicalCouncilNumber","HemoPhysicianProfile",new[]{"OrgLocationGUID","MedicalCouncilNumber"},unique:true);
        migrationBuilder.AddColumn<Guid>("PhysicianUserGUID","PatientAdmission",type:"uniqueidentifier",nullable:true);
        migrationBuilder.CreateIndex("IX_PatientAdmission_OrgLocationGUID_PhysicianUserGUID","PatientAdmission",new[]{"OrgLocationGUID","PhysicianUserGUID"});
        migrationBuilder.AddForeignKey(name:"FK_PatientAdmission_HemoPhysicianProfile_OrgLocationGUID_PhysicianUserGUID",table:"PatientAdmission",
            columns:new[]{"OrgLocationGUID","PhysicianUserGUID"},principalTable:"HemoPhysicianProfile",principalColumns:new[]{"OrgLocationGUID","UserGUID"},onDelete:ReferentialAction.Restrict);
    }
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey("FK_PatientAdmission_HemoPhysicianProfile_OrgLocationGUID_PhysicianUserGUID","PatientAdmission");
        migrationBuilder.DropIndex("IX_PatientAdmission_OrgLocationGUID_PhysicianUserGUID","PatientAdmission");
        migrationBuilder.DropColumn("PhysicianUserGUID","PatientAdmission");
        migrationBuilder.DropTable("HemoPhysicianProfile");
    }
}
