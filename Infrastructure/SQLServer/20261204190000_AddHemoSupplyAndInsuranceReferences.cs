using Infrastructure.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace Infrastructure.SQLServer;
[DbContext(typeof(ApplicationDbContext))]
[Migration("20261204190000_AddHemoSupplyAndInsuranceReferences")]
public partial class AddHemoSupplyAndInsuranceReferences : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(name:"HemoInsurance",columns:table=>new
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
            table.PrimaryKey("PK_HemoInsurance",x=>x.GUID);
            table.UniqueConstraint("AK_HemoInsurance_OrgLocationGUID_GUID",x=>new{x.OrgLocationGUID,x.GUID});
            table.ForeignKey("FK_HemoInsurance_OrgLocation_OrgLocationGUID",x=>x.OrgLocationGUID,"OrgLocation","GUID",onDelete:ReferentialAction.Restrict);
        });
        migrationBuilder.CreateIndex("IX_HemoInsurance_OrgLocationGUID_Name","HemoInsurance",new[]{"OrgLocationGUID","Name"},unique:true);
        migrationBuilder.CreateTable(name:"HemoSupplySource",columns:table=>new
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
            Name = table.Column<string>(type:"nvarchar(200)",maxLength:200,nullable:false),
            Active = table.Column<bool>(type:"bit",nullable:false),
            Version = table.Column<byte[]>(type:"rowversion",rowVersion:true,nullable:false)
        },constraints:table=>
        {
            table.PrimaryKey("PK_HemoSupplySource",x=>x.GUID);
            table.UniqueConstraint("AK_HemoSupplySource_OrgLocationGUID_GUID",x=>new{x.OrgLocationGUID,x.GUID});
            table.ForeignKey("FK_HemoSupplySource_OrgLocation_OrgLocationGUID",x=>x.OrgLocationGUID,"OrgLocation","GUID",onDelete:ReferentialAction.Restrict);
        });
        migrationBuilder.CreateIndex("IX_HemoSupplySource_OrgLocationGUID_Name","HemoSupplySource",new[]{"OrgLocationGUID","Name"},unique:true);
        migrationBuilder.AddUniqueConstraint("AK_HemoEquipment_OrgLocationGUID_GUID","HemoEquipment",new[]{"OrgLocationGUID","GUID"});
        migrationBuilder.AddColumn<Guid>("InsuranceGUID","PatientAdmission",type:"uniqueidentifier",nullable:true);
        migrationBuilder.CreateIndex("IX_PatientAdmission_OrgLocationGUID_InsuranceGUID","PatientAdmission",new[]{"OrgLocationGUID","InsuranceGUID"});
        migrationBuilder.AddForeignKey(name:"FK_PatientAdmission_HemoInsurance_OrgLocationGUID_InsuranceGUID",table:"PatientAdmission",columns:new[]{"OrgLocationGUID","InsuranceGUID"},principalTable:"HemoInsurance",principalColumns:new[]{"OrgLocationGUID","GUID"},onDelete:ReferentialAction.Restrict);
        migrationBuilder.AddColumn<Guid>("SupplySourceGUID","BankBloodUnit",type:"uniqueidentifier",nullable:true);
        migrationBuilder.CreateIndex("IX_BankBloodUnit_OrgLocationGUID_SupplySourceGUID","BankBloodUnit",new[]{"OrgLocationGUID","SupplySourceGUID"});
        migrationBuilder.AddForeignKey(name:"FK_BankBloodUnit_HemoSupplySource_OrgLocationGUID_SupplySourceGUID",table:"BankBloodUnit",columns:new[]{"OrgLocationGUID","SupplySourceGUID"},principalTable:"HemoSupplySource",principalColumns:new[]{"OrgLocationGUID","GUID"},onDelete:ReferentialAction.Restrict);
        migrationBuilder.AddColumn<Guid>("EquipmentGUID","BankBloodUnit",type:"uniqueidentifier",nullable:true);
        migrationBuilder.CreateIndex("IX_BankBloodUnit_OrgLocationGUID_EquipmentGUID","BankBloodUnit",new[]{"OrgLocationGUID","EquipmentGUID"});
        migrationBuilder.AddForeignKey(name:"FK_BankBloodUnit_HemoEquipment_OrgLocationGUID_EquipmentGUID",table:"BankBloodUnit",columns:new[]{"OrgLocationGUID","EquipmentGUID"},principalTable:"HemoEquipment",principalColumns:new[]{"OrgLocationGUID","GUID"},onDelete:ReferentialAction.Restrict);
        migrationBuilder.AddColumn<Guid>("EquipmentGUID","BankTemperatureLog",type:"uniqueidentifier",nullable:true);
        migrationBuilder.CreateIndex("IX_BankTemperatureLog_OrgLocationGUID_EquipmentGUID","BankTemperatureLog",new[]{"OrgLocationGUID","EquipmentGUID"});
        migrationBuilder.AddForeignKey(name:"FK_BankTemperatureLog_HemoEquipment_OrgLocationGUID_EquipmentGUID",table:"BankTemperatureLog",columns:new[]{"OrgLocationGUID","EquipmentGUID"},principalTable:"HemoEquipment",principalColumns:new[]{"OrgLocationGUID","GUID"},onDelete:ReferentialAction.Restrict);
    }
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey("FK_BankTemperatureLog_HemoEquipment_OrgLocationGUID_EquipmentGUID","BankTemperatureLog");
        migrationBuilder.DropIndex("IX_BankTemperatureLog_OrgLocationGUID_EquipmentGUID","BankTemperatureLog");
        migrationBuilder.DropColumn("EquipmentGUID","BankTemperatureLog");
        migrationBuilder.DropForeignKey("FK_BankBloodUnit_HemoEquipment_OrgLocationGUID_EquipmentGUID","BankBloodUnit");
        migrationBuilder.DropIndex("IX_BankBloodUnit_OrgLocationGUID_EquipmentGUID","BankBloodUnit");
        migrationBuilder.DropColumn("EquipmentGUID","BankBloodUnit");
        migrationBuilder.DropForeignKey("FK_BankBloodUnit_HemoSupplySource_OrgLocationGUID_SupplySourceGUID","BankBloodUnit");
        migrationBuilder.DropIndex("IX_BankBloodUnit_OrgLocationGUID_SupplySourceGUID","BankBloodUnit");
        migrationBuilder.DropColumn("SupplySourceGUID","BankBloodUnit");
        migrationBuilder.DropForeignKey("FK_PatientAdmission_HemoInsurance_OrgLocationGUID_InsuranceGUID","PatientAdmission");
        migrationBuilder.DropIndex("IX_PatientAdmission_OrgLocationGUID_InsuranceGUID","PatientAdmission");
        migrationBuilder.DropColumn("InsuranceGUID","PatientAdmission");
        migrationBuilder.DropUniqueConstraint("AK_HemoEquipment_OrgLocationGUID_GUID","HemoEquipment");
        migrationBuilder.DropTable("HemoInsurance");
        migrationBuilder.DropTable("HemoSupplySource");
    }
}
