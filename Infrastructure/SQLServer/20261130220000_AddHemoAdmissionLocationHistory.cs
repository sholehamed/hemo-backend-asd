using Infrastructure.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace Infrastructure.SQLServer;
[DbContext(typeof(ApplicationDbContext))]
[Migration("20261130220000_AddHemoAdmissionLocationHistory")]
public partial class AddHemoAdmissionLocationHistory : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(name:"PatientAdmissionLocationEvent",columns:table=>new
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
            PatientAdmissionGUID = table.Column<Guid>(type:"uniqueidentifier",nullable:false),
            PreviousBedGUID = table.Column<Guid>(type:"uniqueidentifier",nullable:true),
            PreviousWard = table.Column<string>(type:"nvarchar(100)",maxLength:100,nullable:true),
            PreviousRoomName = table.Column<string>(type:"nvarchar(64)",maxLength:64,nullable:true),
            PreviousBedNumber = table.Column<string>(type:"nvarchar(64)",maxLength:64,nullable:true),
            BedGUID = table.Column<Guid>(type:"uniqueidentifier",nullable:true),
            Ward = table.Column<string>(type:"nvarchar(100)",maxLength:100,nullable:false),
            RoomName = table.Column<string>(type:"nvarchar(64)",maxLength:64,nullable:true),
            BedNumber = table.Column<string>(type:"nvarchar(64)",maxLength:64,nullable:false),
            Action = table.Column<string>(type:"nvarchar(24)",maxLength:24,nullable:false),
            ActorUserGUID = table.Column<Guid>(type:"uniqueidentifier",nullable:false),
            ActorRoleGUID = table.Column<Guid>(type:"uniqueidentifier",nullable:false),
            OccurredAt = table.Column<DateTime>(type:"datetime2",nullable:false)
        },constraints:table=>
        {
            table.PrimaryKey("PK_PatientAdmissionLocationEvent",x=>x.GUID);
            table.ForeignKey("FK_PatientAdmissionLocationEvent_PatientAdmission_PatientAdmissionGUID",x=>x.PatientAdmissionGUID,"PatientAdmission","GUID",onDelete:ReferentialAction.Restrict);
        });
        migrationBuilder.CreateIndex("IX_PatientAdmissionLocationEvent_PatientAdmissionGUID_OccurredAt","PatientAdmissionLocationEvent",new[]{"PatientAdmissionGUID","OccurredAt"});
    }
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("PatientAdmissionLocationEvent");
    }
}
