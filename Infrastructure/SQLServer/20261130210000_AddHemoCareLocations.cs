using Infrastructure.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace Infrastructure.SQLServer;
[DbContext(typeof(ApplicationDbContext))]
[Migration("20261130210000_AddHemoCareLocations")]
public partial class AddHemoCareLocations : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(name:"HemoWard",columns:table=>new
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
            Active = table.Column<bool>(type:"bit",nullable:false),
            Version = table.Column<byte[]>(type:"rowversion",rowVersion:true,nullable:false)
        },constraints:table=>
        {
            table.PrimaryKey("PK_HemoWard",x=>x.GUID);
            table.UniqueConstraint("AK_HemoWard_OrgLocationGUID_GUID",x=>new{x.OrgLocationGUID,x.GUID});
            table.ForeignKey("FK_HemoWard_OrgLocation_OrgLocationGUID",x=>x.OrgLocationGUID,"OrgLocation","GUID",onDelete:ReferentialAction.Restrict);
        });
        migrationBuilder.CreateIndex("IX_HemoWard_OrgLocationGUID_Name","HemoWard",new[]{"OrgLocationGUID","Name"},unique:true);
        migrationBuilder.CreateTable(name:"HemoRoom",columns:table=>new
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
            WardGUID = table.Column<Guid>(type:"uniqueidentifier",nullable:false),
            Name = table.Column<string>(type:"nvarchar(64)",maxLength:64,nullable:false),
            Active = table.Column<bool>(type:"bit",nullable:false),
            Version = table.Column<byte[]>(type:"rowversion",rowVersion:true,nullable:false)
        },constraints:table=>
        {
            table.PrimaryKey("PK_HemoRoom",x=>x.GUID);
            table.UniqueConstraint("AK_HemoRoom_OrgLocationGUID_GUID",x=>new{x.OrgLocationGUID,x.GUID});
            table.ForeignKey("FK_HemoRoom_OrgLocation_OrgLocationGUID",x=>x.OrgLocationGUID,"OrgLocation","GUID",onDelete:ReferentialAction.Restrict);
            table.ForeignKey("FK_HemoRoom_HemoWard_OrgLocationGUID_WardGUID",x=>new{x.OrgLocationGUID,x.WardGUID},"HemoWard",new[]{"OrgLocationGUID","GUID"},onDelete:ReferentialAction.Restrict);
        });
        migrationBuilder.CreateIndex("IX_HemoRoom_OrgLocationGUID_WardGUID_Name","HemoRoom",new[]{"OrgLocationGUID","WardGUID","Name"},unique:true);
        migrationBuilder.CreateTable(name:"HemoBed",columns:table=>new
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
            RoomGUID = table.Column<Guid>(type:"uniqueidentifier",nullable:false),
            Number = table.Column<string>(type:"nvarchar(64)",maxLength:64,nullable:false),
            Active = table.Column<bool>(type:"bit",nullable:false),
            Version = table.Column<byte[]>(type:"rowversion",rowVersion:true,nullable:false)
        },constraints:table=>
        {
            table.PrimaryKey("PK_HemoBed",x=>x.GUID);
            table.UniqueConstraint("AK_HemoBed_OrgLocationGUID_GUID",x=>new{x.OrgLocationGUID,x.GUID});
            table.ForeignKey("FK_HemoBed_OrgLocation_OrgLocationGUID",x=>x.OrgLocationGUID,"OrgLocation","GUID",onDelete:ReferentialAction.Restrict);
            table.ForeignKey("FK_HemoBed_HemoRoom_OrgLocationGUID_RoomGUID",x=>new{x.OrgLocationGUID,x.RoomGUID},"HemoRoom",new[]{"OrgLocationGUID","GUID"},onDelete:ReferentialAction.Restrict);
        });
        migrationBuilder.CreateIndex("IX_HemoBed_OrgLocationGUID_RoomGUID_Number","HemoBed",new[]{"OrgLocationGUID","RoomGUID","Number"},unique:true);
        migrationBuilder.AddColumn<Guid>("BedGUID","PatientAdmission",type:"uniqueidentifier",nullable:true);
        migrationBuilder.AddColumn<string>("RoomName","PatientAdmission",type:"nvarchar(64)",maxLength:64,nullable:true);
        migrationBuilder.CreateIndex("IX_PatientAdmission_OrgLocationGUID_BedGUID","PatientAdmission",new[]{"OrgLocationGUID","BedGUID"});
        migrationBuilder.AddForeignKey(name:"FK_PatientAdmission_HemoBed_OrgLocationGUID_BedGUID",table:"PatientAdmission",
            columns:new[]{"OrgLocationGUID","BedGUID"},principalTable:"HemoBed",principalColumns:new[]{"OrgLocationGUID","GUID"},onDelete:ReferentialAction.Restrict);
    }
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey("FK_PatientAdmission_HemoBed_OrgLocationGUID_BedGUID","PatientAdmission");
        migrationBuilder.DropIndex("IX_PatientAdmission_OrgLocationGUID_BedGUID","PatientAdmission");
        migrationBuilder.DropColumn("BedGUID","PatientAdmission");
        migrationBuilder.DropColumn("RoomName","PatientAdmission");
        migrationBuilder.DropTable("HemoBed");
        migrationBuilder.DropTable("HemoRoom");
        migrationBuilder.DropTable("HemoWard");
    }
}
