using Application.Common.Utility.Security;
using Domain.Entities;
using Infrastructure.Data;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Xunit;

namespace Hemo.Admission.Tests;

public class R05UpgradeTests
{
    [Fact]
    [Trait("Category", "SqlServer")]
    public async Task PopulatedPreR05DatabaseUpgradesWithoutChangingLegacyRecords()
    {
        var connection = Environment.GetEnvironmentVariable("HEMO_TEST_SQL");
        Assert.False(string.IsNullOrWhiteSpace(connection), "An isolated SQL test server is required.");
        var cs = new SqlConnectionStringBuilder(connection)
        {
            InitialCatalog = "Hemo_R05_upgrade_" + Guid.NewGuid().ToString("N")
        };
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(cs.ConnectionString).Options;
        await using var db = new ApplicationDbContext(options, new AuthService(new HttpContextAccessor()));
        var migrations = db.Database.GetMigrations().ToArray();
        var first = Array.IndexOf(migrations, "20261130200000_AddHemoPhysicianProfile");
        Assert.True(first > 0);
        var baseline = migrations[first - 1];
        var org = new OrgLocation
        {
            Name = "Synthetic upgrade centre", Gkey = 920051, Path = "/920051/", Level = 1,
            Created = DateTime.UtcNow, LastModified = DateTime.UtcNow,
            CreatedByIP = "test", LastModifiedByIP = "test"
        };
        var patient = new Patient
        {
            OrgLocationGUID = org.GUID, IdentificationType = "Passport", IdentificationNumber = "R05-SYNTHETIC",
            FirstName = "Synthetic", LastName = "Patient", Created = DateTime.UtcNow,
            LastModified = DateTime.UtcNow, CreatedByIP = "test", LastModifiedByIP = "test"
        };
        var admissionId = Guid.NewGuid();
        var unitId = Guid.NewGuid();
        var logId = Guid.NewGuid();
        var actor = Guid.NewGuid();
        var role = Guid.NewGuid();
        var now = new DateTime(2026, 11, 29, 10, 0, 0, DateTimeKind.Utc);
        try
        {
            await db.GetService<IMigrator>().MigrateAsync(baseline);
            Assert.Equal(migrations.Take(first), await db.Database.GetAppliedMigrationsAsync());
            // These two tables have no R05 schema changes.
            db.Add(org);
            await db.SaveChangesAsync();
            db.Add(patient);
            await db.SaveChangesAsync();

            // Write the old schema explicitly; the current EF model has columns that do not exist yet.
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO [PatientAdmission]
                ([GUID],[Created],[CreatedBy],[CreatedByIP],[LastModified],[LastModifiedBy],[LastModifiedByIP],[IsDelete],
                 [PatientGUID],[OrgLocationGUID],[HISNumber],[Ward],[BedNumber],[Physician],[AdmissionType],[Insurance],
                 [TransfusionHistory],[Allergy],[Leukoreduced],[Irradiated],[Alloantibody],[AdmittedAt],
                 [IdentityStatus],[WristbandCode],[Status],[ClearanceChecklist])
                VALUES ({admissionId},{now},{actor},N'test',{now},{actor},N'test',0,
                 {patient.GUID},{org.GUID},N'R05-HIS',N'Legacy ward',N'07',N'Legacy physician',N'Inpatient',N'Legacy insurance',
                 N'Unknown',0,0,0,0,{now},N'Verified',N'HEMO-R05-UPGRADE',N'Active',0);
                INSERT INTO [BankBloodUnit]
                ([GUID],[Created],[CreatedBy],[CreatedByIP],[LastModified],[LastModifiedBy],[LastModifiedByIP],[IsDelete],
                 [OrgLocationGUID],[UnitCode],[ProductCode],[BloodGroup],[SupplySource],[EquipmentCode],[ReceivedAt],[ExpiresAt],[Status])
                VALUES ({unitId},{now},{actor},N'test',{now},{actor},N'test',0,
                 {org.GUID},N'R05-UNIT',N'RBC',N'O+',N'Legacy source',N'LEGACY-FRIDGE',{now},{now.AddDays(10)},N'Quarantined');
                INSERT INTO [BankTemperatureLog]
                ([GUID],[Created],[CreatedBy],[CreatedByIP],[LastModified],[LastModifiedBy],[LastModifiedByIP],[IsDelete],
                 [OrgLocationGUID],[EquipmentCode],[MeasuredAt],[RecordedAt],[Temperature],[Assessment],[Notes],[ActorUserGUID],[ActorRoleGUID])
                VALUES ({logId},{now},{actor},N'test',{now},{actor},N'test',0,
                 {org.GUID},N'LEGACY-FRIDGE',{now},{now},8.25,N'Concern',N'Historical evidence',{actor},{role});
                """);
            var admissionVersion = await db.Database.SqlQuery<byte[]>($"SELECT [Version] AS [Value] FROM [PatientAdmission] WHERE [GUID]={admissionId}").SingleAsync();
            var unitVersion = await db.Database.SqlQuery<byte[]>($"SELECT [Version] AS [Value] FROM [BankBloodUnit] WHERE [GUID]={unitId}").SingleAsync();

            db.ChangeTracker.Clear();
            await db.Database.MigrateAsync();
            Assert.Equal(migrations, await db.Database.GetAppliedMigrationsAsync());
            Assert.Empty(await db.Database.GetPendingMigrationsAsync());
            Assert.False(db.Database.HasPendingModelChanges());

            var admission = await db.PatientAdmission.AsNoTracking().SingleAsync(x => x.GUID == admissionId);
            Assert.Equal(patient.GUID, admission.PatientGUID);
            Assert.Equal(org.GUID, admission.OrgLocationGUID);
            Assert.Equal("R05-HIS", admission.HISNumber);
            Assert.Equal("Legacy ward", admission.Ward);
            Assert.Equal("07", admission.BedNumber);
            Assert.Equal("Legacy physician", admission.Physician);
            Assert.Equal("Legacy insurance", admission.Insurance);
            Assert.Equal("Verified", admission.IdentityStatus);
            Assert.Equal("Active", admission.Status);
            Assert.Equal(admissionVersion, admission.Version);
            Assert.Null(admission.PhysicianUserGUID);
            Assert.Null(admission.BedGUID);
            Assert.Null(admission.RoomName);
            Assert.Null(admission.InsuranceGUID);
            Assert.Empty(await db.PatientAdmissionLocationEvent.AsNoTracking().ToListAsync());

            var unit = await db.BankBloodUnit.AsNoTracking().SingleAsync(x => x.GUID == unitId);
            Assert.Equal("Legacy source", unit.SupplySource);
            Assert.Equal("LEGACY-FRIDGE", unit.EquipmentCode);
            Assert.Equal("Quarantined", unit.Status);
            Assert.Equal(unitVersion, unit.Version);
            Assert.Null(unit.SupplySourceGUID);
            Assert.Null(unit.EquipmentGUID);
            var log = await db.BankTemperatureLog.AsNoTracking().SingleAsync(x => x.GUID == logId);
            Assert.Equal("LEGACY-FRIDGE", log.EquipmentCode);
            Assert.Equal("Concern", log.Assessment);
            Assert.Equal(8.25m, log.Temperature);
            Assert.Equal("Historical evidence", log.Notes);
            Assert.Equal(actor, log.ActorUserGUID);
            Assert.Equal(role, log.ActorRoleGUID);
            Assert.Null(log.EquipmentGUID);
            Assert.Empty(await db.HemoPhysicianProfile.AsNoTracking().ToListAsync());
            Assert.Empty(await db.HemoWard.AsNoTracking().ToListAsync());
            Assert.Empty(await db.HemoInsurance.AsNoTracking().ToListAsync());
            Assert.Empty(await db.HemoSupplySource.AsNoTracking().ToListAsync());
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }
}
