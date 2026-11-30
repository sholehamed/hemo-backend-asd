using Application.Common.Utility.Security;
using Domain.Entities;
using Infrastructure.Data;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Xunit;
namespace Hemo.Admission.Tests;
public class AdmissionModelTests
{
    private static ApplicationDbContext Context(string connection)=>new(
        new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).Options,
        new AuthService(new HttpContextAccessor()));
    [Fact]
    public void ModelUsesUniqueIdentityAndAdmissionIndexesAndConcurrency()
    {
        using var db=Context("Server=localhost;Database=HemoModelContract;Integrated Security=True;TrustServerCertificate=True");
        var patient=db.Model.FindEntityType(typeof(Patient))!;
        var admission=db.Model.FindEntityType(typeof(PatientAdmission))!;
        Assert.Contains(patient.GetIndexes(),i=>i.IsUnique&&i.Properties.Any(p=>p.Name=="IdentificationNumber")&&i.Properties.Any(p=>p.Name=="OrgLocationGUID"));
        Assert.Contains(admission.GetIndexes(),i=>i.IsUnique&&i.Properties.Any(p=>p.Name=="HISNumber")&&i.Properties.Any(p=>p.Name=="OrgLocationGUID"));
        Assert.True(admission.FindProperty(nameof(PatientAdmission.Version))!.IsConcurrencyToken);
        Assert.Contains(admission.GetForeignKeys(),f=>f.PrincipalEntityType.ClrType==typeof(Patient));
        Assert.NotNull(db.Model.FindEntityType(typeof(PatientAdmissionReview)));
    }
    [Fact]
    public void PhysicianLinkIsNullableAndDatabaseEnforcesFacility()
    {
        using var db=Context("Server=localhost;Database=HemoModelContract;Integrated Security=True;TrustServerCertificate=True");
        var profile=db.Model.FindEntityType(typeof(HemoPhysicianProfile))!;
        var admission=db.Model.FindEntityType(typeof(PatientAdmission))!;
        Assert.True(admission.FindProperty(nameof(PatientAdmission.PhysicianUserGUID))!.IsNullable);
        Assert.True(profile.FindProperty(nameof(HemoPhysicianProfile.Version))!.IsConcurrencyToken);
        Assert.Contains(profile.GetKeys(),k=>k.Properties.Select(p=>p.Name).SequenceEqual(new[]{"OrgLocationGUID","UserGUID"}));
        Assert.Contains(profile.GetIndexes(),i=>i.IsUnique&&i.Properties.Select(p=>p.Name).SequenceEqual(new[]{"OrgLocationGUID","MedicalCouncilNumber"}));
        var fk=Assert.Single(admission.GetForeignKeys().Where(f=>f.PrincipalEntityType.ClrType==typeof(HemoPhysicianProfile)));
        Assert.False(fk.IsRequired);
        Assert.Equal(DeleteBehavior.Restrict,fk.DeleteBehavior);
        Assert.Equal(new[]{"OrgLocationGUID","PhysicianUserGUID"},fk.Properties.Select(p=>p.Name));
        Assert.Equal(new[]{"OrgLocationGUID","UserGUID"},fk.PrincipalKey.Properties.Select(p=>p.Name));
        var sql=db.GetService<IMigrator>().GenerateScript("20261128010000_AddHemoQualityManagement","20261130200000_AddHemoPhysicianProfile");
        Assert.Contains("CREATE TABLE [HemoPhysicianProfile]",sql);
        Assert.Contains("ADD [PhysicianUserGUID] uniqueidentifier NULL",sql);
        Assert.DoesNotContain("UPDATE [PatientAdmission]",sql);
        Assert.DoesNotContain("DROP TABLE",sql);
    }
    [Fact]
    public void NewMigrationCanGenerateSql()
    {
        using var db=Context("Server=localhost;Database=HemoModelContract;Integrated Security=True;TrustServerCertificate=True");
        var migrations=db.Database.GetMigrations().ToArray();
        var index=Array.IndexOf(migrations,"20261127180000_AddHemoAdmission");
        Assert.True(index>0);
        var sql=db.GetService<IMigrator>().GenerateScript(migrations[index-1],migrations[index]);
        Assert.Contains("CREATE TABLE [Patient]",sql);
        Assert.Contains("CREATE TABLE [PatientAdmission]",sql);
        Assert.Contains("CREATE TABLE [PatientAdmissionReview]",sql);
        Assert.DoesNotContain("DROP TABLE",sql);
    }
    [Fact]
    [Trait("Category","SqlServer")]
    public async Task MigrationsApplyOnIsolatedDatabase()
    {
        var connection=Environment.GetEnvironmentVariable("HEMO_TEST_SQL");
        Assert.False(string.IsNullOrWhiteSpace(connection),"Set HEMO_TEST_SQL to an isolated test server connection.");
        var builder=new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(connection){InitialCatalog="Hemo_ST02_"+Guid.NewGuid().ToString("N")};
        await using var db=Context(builder.ConnectionString);
        try
        {
            await db.Database.MigrateAsync();
            Assert.Contains("20261127180000_AddHemoAdmission",await db.Database.GetAppliedMigrationsAsync());
            Assert.Empty(await db.Patient.AsNoTracking().ToListAsync());
            Assert.Empty(await db.PatientAdmission.AsNoTracking().ToListAsync());
            Assert.Empty(await db.PatientAdmissionReview.AsNoTracking().ToListAsync());
            Assert.Contains("20261130200000_AddHemoPhysicianProfile",await db.Database.GetAppliedMigrationsAsync());
            Assert.Empty(await db.HemoPhysicianProfile.AsNoTracking().ToListAsync());
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }
}
