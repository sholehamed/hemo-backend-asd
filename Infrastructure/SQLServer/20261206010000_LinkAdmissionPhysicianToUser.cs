using Infrastructure.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace Infrastructure.SQLServer;
[DbContext(typeof(ApplicationDbContext))]
[Migration("20261206010000_LinkAdmissionPhysicianToUser")]
public partial class LinkAdmissionPhysicianToUser : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey("FK_PatientAdmission_HemoPhysicianProfile_OrgLocationGUID_PhysicianUserGUID","PatientAdmission");
        migrationBuilder.CreateIndex("IX_PatientAdmission_PhysicianUserGUID","PatientAdmission","PhysicianUserGUID");
        migrationBuilder.AddForeignKey(name:"FK_PatientAdmission_User_PhysicianUserGUID",table:"PatientAdmission",column:"PhysicianUserGUID",principalTable:"User",principalColumn:"GUID",onDelete:ReferentialAction.Restrict);
    }
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Refuse a lossy downgrade: the old FK cannot represent unprofiled physicians.
        migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM [PatientAdmission] a WHERE a.[PhysicianUserGUID] IS NOT NULL AND NOT EXISTS (SELECT 1 FROM [HemoPhysicianProfile] p WHERE p.[OrgLocationGUID]=a.[OrgLocationGUID] AND p.[UserGUID]=a.[PhysicianUserGUID])) THROW 51000, 'Create missing physician profiles before downgrading R07.', 1;");
        migrationBuilder.DropForeignKey("FK_PatientAdmission_User_PhysicianUserGUID","PatientAdmission");
        migrationBuilder.DropIndex("IX_PatientAdmission_PhysicianUserGUID","PatientAdmission");
        migrationBuilder.AddForeignKey(name:"FK_PatientAdmission_HemoPhysicianProfile_OrgLocationGUID_PhysicianUserGUID",table:"PatientAdmission",columns:new[]{"OrgLocationGUID","PhysicianUserGUID"},principalTable:"HemoPhysicianProfile",principalColumns:new[]{"OrgLocationGUID","UserGUID"},onDelete:ReferentialAction.Restrict);
    }
}
