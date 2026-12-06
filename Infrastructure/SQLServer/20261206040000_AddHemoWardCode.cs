using Infrastructure.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace Infrastructure.SQLServer;
[DbContext(typeof(ApplicationDbContext))]
[Migration("20261206040000_AddHemoWardCode")]
public partial class AddHemoWardCode : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>("Code","HemoWard",type:"varchar(16)",unicode:false,maxLength:16,nullable:true);
        migrationBuilder.CreateIndex("IX_HemoWard_OrgLocationGUID_Code","HemoWard",new[]{"OrgLocationGUID","Code"},unique:true,filter:"[Code] IS NOT NULL");
    }
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex("IX_HemoWard_OrgLocationGUID_Code","HemoWard");
        migrationBuilder.DropColumn("Code","HemoWard");
    }
}
