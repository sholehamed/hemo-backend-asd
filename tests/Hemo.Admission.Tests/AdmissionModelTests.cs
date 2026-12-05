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
    public void PhysicianLinkIsNullableAndReferencesExistingUserWithoutProfile()
    {
        using var db=Context("Server=localhost;Database=HemoModelContract;Integrated Security=True;TrustServerCertificate=True");
        var profile=db.Model.FindEntityType(typeof(HemoPhysicianProfile))!;
        var admission=db.Model.FindEntityType(typeof(PatientAdmission))!;
        Assert.True(admission.FindProperty(nameof(PatientAdmission.PhysicianUserGUID))!.IsNullable);
        Assert.True(profile.FindProperty(nameof(HemoPhysicianProfile.Version))!.IsConcurrencyToken);
        Assert.Contains(profile.GetKeys(),k=>k.Properties.Select(p=>p.Name).SequenceEqual(new[]{"OrgLocationGUID","UserGUID"}));
        Assert.Contains(profile.GetIndexes(),i=>i.IsUnique&&i.Properties.Select(p=>p.Name).SequenceEqual(new[]{"OrgLocationGUID","MedicalCouncilNumber"}));
        var fk=Assert.Single(admission.GetForeignKeys().Where(f=>f.PrincipalEntityType.ClrType==typeof(User)));
        Assert.False(fk.IsRequired);
        Assert.Equal(DeleteBehavior.Restrict,fk.DeleteBehavior);
        Assert.Equal(new[]{"PhysicianUserGUID"},fk.Properties.Select(p=>p.Name));
        Assert.Equal(new[]{"GUID"},fk.PrincipalKey.Properties.Select(p=>p.Name));
        Assert.DoesNotContain(admission.GetForeignKeys(),f=>f.PrincipalEntityType.ClrType==typeof(HemoPhysicianProfile));
        Assert.Contains(admission.GetIndexes(),i=>i.Properties.Select(p=>p.Name).SequenceEqual(new[]{"OrgLocationGUID","PhysicianUserGUID"}));
        Assert.Contains(admission.GetIndexes(),i=>i.Properties.Select(p=>p.Name).SequenceEqual(new[]{"PhysicianUserGUID"}));
        var sql=db.GetService<IMigrator>().GenerateScript("20261128010000_AddHemoQualityManagement","20261130200000_AddHemoPhysicianProfile");
        Assert.Contains("CREATE TABLE [HemoPhysicianProfile]",sql);
        Assert.Contains("ADD [PhysicianUserGUID] uniqueidentifier NULL",sql);
        Assert.DoesNotContain("UPDATE [PatientAdmission]",sql);
        Assert.DoesNotContain("DROP TABLE",sql);
        var upgrade=db.GetService<IMigrator>().GenerateScript("20261204190000_AddHemoSupplyAndInsuranceReferences","20261206010000_LinkAdmissionPhysicianToUser");
        Assert.Contains("DROP CONSTRAINT [FK_PatientAdmission_HemoPhysicianProfile_OrgLocationGUID_PhysicianUserGUID]",upgrade);
        Assert.Contains("FOREIGN KEY ([PhysicianUserGUID]) REFERENCES [User] ([GUID])",upgrade);
        Assert.DoesNotContain("UPDATE [PatientAdmission]",upgrade);
        Assert.DoesNotContain("DROP COLUMN",upgrade);
        Assert.DoesNotContain("DROP TABLE",upgrade);
        var downgrade=db.GetService<IMigrator>().GenerateScript("20261206010000_LinkAdmissionPhysicianToUser","20261204190000_AddHemoSupplyAndInsuranceReferences");
        Assert.Contains("Create missing physician profiles before downgrading R07.",downgrade);
        Assert.Contains("FOREIGN KEY ([OrgLocationGUID], [PhysicianUserGUID]) REFERENCES [HemoPhysicianProfile] ([OrgLocationGUID], [UserGUID])",downgrade);
    }
    [Fact]
    public void CareLocationHierarchyEnforcesFacilityAndRetainsLegacyAdmissionFields()
    {
        using var db=Context("Server=localhost;Database=HemoModelContract;Integrated Security=True;TrustServerCertificate=True");
        var pairs=new[]{(typeof(HemoRoom),typeof(HemoWard),"WardGUID"),(typeof(HemoBed),typeof(HemoRoom),"RoomGUID"),(typeof(PatientAdmission),typeof(HemoBed),"BedGUID")};
        foreach(var (child,parent,key) in pairs)
        {
            var entity=db.Model.FindEntityType(child)!;
            var fk=Assert.Single(entity.GetForeignKeys().Where(x=>x.PrincipalEntityType.ClrType==parent));
            Assert.Equal(new[]{"OrgLocationGUID",key},fk.Properties.Select(x=>x.Name));
            Assert.Equal(new[]{"OrgLocationGUID","GUID"},fk.PrincipalKey.Properties.Select(x=>x.Name));
            Assert.Equal(DeleteBehavior.Restrict,fk.DeleteBehavior);
            Assert.Equal(child!=typeof(PatientAdmission),fk.IsRequired);
        }
        foreach(var (type,keys) in new[]{(typeof(HemoWard),new[]{"OrgLocationGUID","Name"}),(typeof(HemoRoom),new[]{"OrgLocationGUID","WardGUID","Name"}),(typeof(HemoBed),new[]{"OrgLocationGUID","RoomGUID","Number"})})
        {
            var entity=db.Model.FindEntityType(type)!;
            Assert.True(entity.FindProperty("Version")!.IsConcurrencyToken);
            Assert.Contains(entity.GetIndexes(),x=>x.IsUnique&&x.Properties.Select(p=>p.Name).SequenceEqual(keys));
        }
        var admission=db.Model.FindEntityType(typeof(PatientAdmission))!;
        Assert.True(admission.FindProperty("BedGUID")!.IsNullable);
        Assert.True(admission.FindProperty("RoomName")!.IsNullable);
        Assert.False(admission.FindProperty("Ward")!.IsNullable);
        Assert.False(admission.FindProperty("BedNumber")!.IsNullable);
        var sql=db.GetService<IMigrator>().GenerateScript("20261130200000_AddHemoPhysicianProfile","20261130210000_AddHemoCareLocations");
        foreach(var table in new[]{"HemoWard","HemoRoom","HemoBed"})Assert.Contains("CREATE TABLE ["+table+"]",sql);
        Assert.Contains("ADD [BedGUID] uniqueidentifier NULL",sql);
        Assert.Contains("ADD [RoomName] nvarchar(64) NULL",sql);
        Assert.DoesNotContain("UPDATE [PatientAdmission]",sql);
        Assert.DoesNotContain("DROP TABLE",sql);
    }
    [Fact]
    public void LocationHistoryIsSeparateFromReviewsAndMigrationIsAdditive()
    {
        using var db=Context("Server=localhost;Database=HemoModelContract;Integrated Security=True;TrustServerCertificate=True");
        var entity=db.Model.FindEntityType(typeof(PatientAdmissionLocationEvent))!;
        var fk=Assert.Single(entity.GetForeignKeys());
        Assert.Equal(typeof(PatientAdmission),fk.PrincipalEntityType.ClrType);
        Assert.Equal(DeleteBehavior.Restrict,fk.DeleteBehavior);
        Assert.Contains(entity.GetIndexes(),x=>x.Properties.Select(p=>p.Name).SequenceEqual(new[]{"PatientAdmissionGUID","OccurredAt"}));
        var sql=db.GetService<IMigrator>().GenerateScript("20261130210000_AddHemoCareLocations","20261130220000_AddHemoAdmissionLocationHistory");
        Assert.Contains("CREATE TABLE [PatientAdmissionLocationEvent]",sql);
        Assert.DoesNotContain("UPDATE [PatientAdmission]",sql);
        Assert.DoesNotContain("INSERT INTO [PatientAdmissionLocationEvent]",sql);
        Assert.DoesNotContain("DROP TABLE",sql);
    }
    [Fact]
    public void InsuranceSupplyAndEquipmentReferencesAreOptionalAndFacilityScoped()
    {
        using var db=Context("Server=localhost;Database=HemoModelContract;Integrated Security=True;TrustServerCertificate=True");
        var refs=new[]{(typeof(PatientAdmission),typeof(HemoInsurance),"InsuranceGUID","Insurance"),(typeof(BankBloodUnit),typeof(HemoSupplySource),"SupplySourceGUID","SupplySource"),(typeof(BankBloodUnit),typeof(HemoEquipment),"EquipmentGUID","EquipmentCode"),(typeof(BankTemperatureLog),typeof(HemoEquipment),"EquipmentGUID","EquipmentCode")};
        foreach(var (owner,target,key,field) in refs)
        {
            var entity=db.Model.FindEntityType(owner)!;
            var fk=Assert.Single(entity.GetForeignKeys(),x=>x.PrincipalEntityType.ClrType==target);
            Assert.False(fk.IsRequired);
            Assert.Equal(DeleteBehavior.Restrict,fk.DeleteBehavior);
            Assert.Equal(new[]{"OrgLocationGUID",key},fk.Properties.Select(x=>x.Name));
            Assert.Equal(new[]{"OrgLocationGUID","GUID"},fk.PrincipalKey.Properties.Select(x=>x.Name));
            Assert.True(entity.FindProperty(key)!.IsNullable);
            Assert.NotNull(entity.FindProperty(field));
        }
        foreach(var type in new[]{typeof(HemoInsurance),typeof(HemoSupplySource)})
        {
            var entity=db.Model.FindEntityType(type)!;
            Assert.True(entity.FindProperty("Version")!.IsConcurrencyToken);
            Assert.Contains(entity.GetIndexes(),x=>x.IsUnique&&x.Properties.Select(p=>p.Name).SequenceEqual(new[]{"OrgLocationGUID","Name"}));
        }
        var sql=db.GetService<IMigrator>().GenerateScript("20261130220000_AddHemoAdmissionLocationHistory","20261204190000_AddHemoSupplyAndInsuranceReferences");
        Assert.Contains("CREATE TABLE [HemoInsurance]",sql);
        Assert.Contains("CREATE TABLE [HemoSupplySource]",sql);
        foreach(var key in new[]{"InsuranceGUID","SupplySourceGUID","EquipmentGUID"})Assert.Contains("ADD ["+key+"] uniqueidentifier NULL",sql);
        Assert.DoesNotContain("UPDATE [PatientAdmission]",sql);
        Assert.DoesNotContain("UPDATE [BankBloodUnit]",sql);
        Assert.DoesNotContain("UPDATE [BankTemperatureLog]",sql);
        Assert.DoesNotContain("DROP TABLE",sql);
        Assert.DoesNotContain("DROP COLUMN",sql);
    }
    [Fact]
    public void AdmissionTypeCatalogUsesScopedOptionalReferenceAndPreservesLegacyCategory()
    {
        using var db=Context("Server=localhost;Database=HemoModelContract;Integrated Security=True;TrustServerCertificate=True");
        var entity=db.Model.FindEntityType(typeof(PatientAdmission))!;
        var fk=Assert.Single(entity.GetForeignKeys(),x=>x.PrincipalEntityType.ClrType==typeof(HemoAdmissionType));
        Assert.False(fk.IsRequired);
        Assert.Equal(DeleteBehavior.Restrict,fk.DeleteBehavior);
        Assert.Equal(new[]{"OrgLocationGUID","AdmissionTypeGUID"},fk.Properties.Select(x=>x.Name));
        Assert.True(entity.FindProperty("AdmissionTypeName")!.IsNullable);
        Assert.False(entity.FindProperty("AdmissionType")!.IsNullable);
        var sql=db.GetService<IMigrator>().GenerateScript("20261206010000_LinkAdmissionPhysicianToUser","20261206020000_AddHemoAdmissionTypes");
        Assert.Contains("CREATE TABLE [HemoAdmissionType]",sql);
        Assert.DoesNotContain("UPDATE [PatientAdmission]",sql);
        Assert.DoesNotContain("DROP COLUMN",sql);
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
            Assert.Contains("20261130210000_AddHemoCareLocations",await db.Database.GetAppliedMigrationsAsync());
            Assert.Empty(await db.HemoWard.AsNoTracking().ToListAsync());
            Assert.Empty(await db.HemoRoom.AsNoTracking().ToListAsync());
            Assert.Empty(await db.HemoBed.AsNoTracking().ToListAsync());
            Assert.Contains("20261130220000_AddHemoAdmissionLocationHistory",await db.Database.GetAppliedMigrationsAsync());
            Assert.Empty(await db.PatientAdmissionLocationEvent.AsNoTracking().ToListAsync());
            Assert.Contains("20261204190000_AddHemoSupplyAndInsuranceReferences",await db.Database.GetAppliedMigrationsAsync());
            Assert.Empty(await db.HemoInsurance.AsNoTracking().ToListAsync());
            Assert.Empty(await db.HemoSupplySource.AsNoTracking().ToListAsync());
            Assert.Contains("20261206010000_LinkAdmissionPhysicianToUser",await db.Database.GetAppliedMigrationsAsync());
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }
}
