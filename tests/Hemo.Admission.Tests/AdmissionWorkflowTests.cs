using Application.Core.PatientAdmission_core;
using Application.Core.MasterData_core;
using System.Security.Claims;
using Application.Common.Exceptions;
using Application.Common.Utility.Security;
using Application.Core.PatientAdmission_core.Commands.CreatePatientAdmission;
using Application.Core.PatientAdmission_core.Commands.ReviewAdmission;
using Application.Core.PatientAdmission_core.Commands.UpdateAdmission;
using Application.Core.PatientAdmission_core.Commands.UpdatePatientIdentity;
using Application.Core.PatientAdmission_core.Queries;
using Application.Repository.Services;
using Domain.Common;
using Domain.Entities;
using Infrastructure.Data;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

namespace Hemo.Admission.Tests;
public class AdmissionWorkflowTests
{
    // Test-only audit stamping: the production interceptor and its Mongo logging are unchanged.
    private sealed class FixtureAudit(AuthService auth):SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData e,InterceptionResult<int> result,CancellationToken ct=default)
        {
            foreach(var entry in e.Context!.ChangeTracker.Entries<AuditedEntity>())
            {
                if(entry.State==EntityState.Added){entry.Entity.Created=DateTime.UtcNow;entry.Entity.CreatedBy=auth.GetUserGUID();entry.Entity.CreatedByIP="test";}
                if(entry.State is EntityState.Added or EntityState.Modified){entry.Entity.LastModified=DateTime.UtcNow;entry.Entity.LastModifiedBy=auth.GetUserGUID();entry.Entity.LastModifiedByIP="test";}
            }
            return ValueTask.FromResult(result);
        }
    }

    [Fact]
    [Trait("Category","SqlServer")]
    public async Task AdmissionLifecyclePersistsAndEnforcesFacilityAndApiScope()
    {
        var connection=Environment.GetEnvironmentVariable("HEMO_TEST_SQL");
        Assert.False(string.IsNullOrWhiteSpace(connection));
        var cs=new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(connection){InitialCatalog="Hemo_ST02_flow_"+Guid.NewGuid().ToString("N")};
        var actor=new User{Username="test-admission",Password="fixture-not-a-login",FirstName="Test",LastName="Operator"};
        var http=new DefaultHttpContext();
        http.User=new ClaimsPrincipal(new ClaimsIdentity(new[]{new Claim("Id",actor.GUID.ToString()),new Claim("UserRoles","910001"),new Claim("UserRoles","910002"),new Claim("UserRoles","910003")},"Fixture"));
        http.Request.Headers["UserRole"]="910001";
        var auth=new AuthService(new HttpContextAccessor{HttpContext=http});
        var options=new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(cs.ConnectionString).AddInterceptors(new FixtureAudit(auth)).Options;
        await using var db=new ApplicationDbContext(options,auth);
        var ct=CancellationToken.None;
        try
        {
            await db.Database.MigrateAsync(ct);
            var orgA=new OrgLocation{Name="Fixture A",Gkey=910001,Path="/910001/",Level=1};
            var orgB=new OrgLocation{Name="Fixture B",Gkey=910002,Path="/910002/",Level=1};
            var admin=await db.Role.SingleOrDefaultAsync(x=>x.Gkey==1,ct)??new Role{Name="Fixture admin",Gkey=1,Path="/1/",Level=1};
            if(db.Entry(admin).State==EntityState.Detached)db.Role.Add(admin);
            var reader=new Role{Name="Fixture reader",Gkey=910003,Path="/1/910003/",Level=2};
            db.AddRange(actor,orgA,orgB,reader);
            db.UserRole.AddRange(new UserRole{UserGUID=actor.GUID,RoleGUID=admin.GUID,OrgLocationGUID=orgA.GUID,Gkey=910001,Sign="fixture",ExpireDate=DateTime.Now.AddDays(1)},
                new UserRole{UserGUID=actor.GUID,RoleGUID=admin.GUID,OrgLocationGUID=orgB.GUID,Gkey=910002,Sign="fixture",ExpireDate=DateTime.Now.AddDays(1)},
                new UserRole{UserGUID=actor.GUID,RoleGUID=reader.GUID,OrgLocationGUID=orgA.GUID,Gkey=910003,Sign="fixture",ExpireDate=DateTime.Now.AddDays(1)});
            var subsystem=new SubSystem{Name="Fixture",Host="localhost",Port=1002,Active=true,Created=DateTime.UtcNow};
            var api=new Api{SubSystemGUID=subsystem.GUID,APITypeName="POST",DownstreamPathTemplate="/Identity/PatientAdmission/Stats",UpstreamPathTemplate="/Identity/PatientAdmission/Stats",Active=true,Title="Fixture stats"};
            var menu=new Menu{label="Fixture",routerLink="/fixture-st02",Gkey=910001,Path="/910001/",Level=1,Created=DateTime.UtcNow};
            db.AddRange(subsystem,api,menu,new RoleAccess{RoleGUID=reader.GUID,MenuGUID=menu.GUID,ApiGUID=api.GUID,Gkey=910001,Path="/910001/",Level=1});
            await db.SaveChangesAsync(ct);
            var patients=new PatientService(db,null!);
            var admissions=new PatientAdmissionService(db,null!);
            var reviews=new PatientAdmissionReviewService(db,null!);
            var roles=new UserRoleService(db,null!,auth);
            var create=new CreatePatientAdmissionCommandHandler(patients,admissions,roles,auth);
            var query=new PatientAdmissionQueryHandler(admissions,patients,reviews,roles,auth);
            var review=new ReviewAdmissionCommandHandler(admissions,reviews,roles,auth);
            var update=new UpdateAdmissionCommandHandler(admissions,roles,auth);
            var identity=new UpdatePatientIdentityCommandHandler(admissions,patients,reviews,roles,auth);
            var command=new CreatePatientAdmissionCommand{IdentificationType="Unknown",FirstName="Test",LastName="Unknown",HisNumber="FIX-01",Ward="Fixture",BedNumber="1",Physician="Fixture"};
            var guid=await create.Handle(command,ct);
            var view=await query.Handle(new PatientAdmissionFindByIdQuery(guid),ct);
            Assert.StartsWith("UNK-",view.IdentificationNumber);
            Assert.StartsWith("HEMO-",view.WristbandCode);
            var temporaryPatientGuid=view.PatientGuid;var originalWristband=view.WristbandCode;var originalNumber=view.HisNumber;
            Assert.Equal("Pending",view.IdentityStatus);
            await Assert.ThrowsAsync<ServiceExeption>(()=>create.Handle(command,ct));
            await Assert.ThrowsAsync<ServiceExeption>(()=>review.Handle(new ReviewAdmissionCommand(guid,"Clearance","Ready",31,null,view.Version),ct));
            await identity.Handle(new UpdatePatientIdentityCommand(guid,"Passport","FIX-PASSPORT","Test","Resolved",null,new DateTime(1980,1,1),"Unknown",null,"Fixture resolution",view.Version),ct);
            view=await query.Handle(new PatientAdmissionFindByIdQuery(guid),ct);
            Assert.Equal("FIX-PASSPORT",view.IdentificationNumber);
            Assert.Equal(temporaryPatientGuid,view.PatientGuid);
            Assert.Equal(originalWristband,view.WristbandCode);
            Assert.Equal(originalNumber,view.HisNumber);
            Assert.Contains(await query.Handle(new PatientAdmissionReviewsQuery(guid),ct),x=>x.Kind=="IdentityUpdate"&&x.Outcome=="Resolved");
            Assert.Equal("Pending",view.IdentityStatus);
            var patientGuid=view.PatientGuid;
            var found=await query.Handle(new PatientFindByIdentityQuery("Passport","fix-passport"),ct);
            Assert.Equal(patientGuid,found!.Guid);
            await update.Handle(new UpdateAdmissionCommand(guid,"Updated ward","2","Fixture",null,null,null,view.Version),ct);
            var oldVersion=view.Version;
            view=await query.Handle(new PatientAdmissionFindByIdQuery(guid),ct);
            Assert.Equal("Updated ward",view.Ward);
            await Assert.ThrowsAsync<ServiceExeption>(()=>update.Handle(new UpdateAdmissionCommand(guid,"Stale","1","Fixture",null,null,null,oldVersion),ct));
            await review.Handle(new ReviewAdmissionCommand(guid,"Identity","Verified",31,null,view.Version),ct);
            view=await query.Handle(new PatientAdmissionFindByIdQuery(guid),ct);
            await review.Handle(new ReviewAdmissionCommand(guid,"History","Reviewed",0,"Fixture review",view.Version),ct);
            view=await query.Handle(new PatientAdmissionFindByIdQuery(guid),ct);
            await review.Handle(new ReviewAdmissionCommand(guid,"Clearance","Ready",31,null,view.Version),ct);
            view=await query.Handle(new PatientAdmissionFindByIdQuery(guid),ct);
            Assert.Equal("ReadyForDischarge",view.Status);
            Assert.Equal(4,(await query.Handle(new PatientAdmissionReviewsQuery(guid),ct)).Count);
            var second=await create.Handle(command with{IdentificationType="Passport",IdentificationNumber="FIX-PASSPORT",FirstName="Test",LastName="Resolved",BirthDate=new DateTime(1980,1,1),HisNumber="FIX-02"},ct);
            Assert.Equal(patientGuid,(await query.Handle(new PatientAdmissionFindByIdQuery(second),ct)).PatientGuid);
            Assert.Equal(2,(await query.Handle(new PatientAdmissionHistoryQuery(guid),ct)).Count);
            Assert.Equal(2,(await query.Handle(new PatientAdmissionStatsQuery(),ct)).Total);
            http.Request.Headers["UserRole"]="910002";
            Assert.Equal(0,(await query.Handle(new PatientAdmissionStatsQuery(),ct)).Total);
            await Assert.ThrowsAsync<ServiceExeption>(()=>query.Handle(new PatientAdmissionFindByIdQuery(guid),ct));
            http.Request.Headers["UserRole"]="910003";
            Assert.Equal(2,(await query.Handle(new PatientAdmissionStatsQuery(),ct)).Total);
            await Assert.ThrowsAsync<ForbiddenAccessException>(()=>create.Handle(command with{HisNumber="FIX-03"},ct));

            // R07: a second unidentified patient cannot be silently merged with a known identity.
            http.Request.Headers["UserRole"]="910001";
            var anotherUnknown=await create.Handle(command with{HisNumber="FIX-R07-UNKNOWN",FirstName="",LastName="",IdentificationNumber="CLIENT-TEMP"},ct);
            var unknownView=await query.Handle(new PatientAdmissionFindByIdQuery(anotherUnknown),ct);
            Assert.StartsWith("UNK-",unknownView.IdentificationNumber);
            Assert.NotEqual(temporaryPatientGuid,unknownView.PatientGuid);
            Assert.Equal("مجهول",unknownView.FirstName);Assert.Equal("الهویه",unknownView.LastName);
            await Assert.ThrowsAsync<ServiceExeption>(()=>identity.Handle(new UpdatePatientIdentityCommand(anotherUnknown,"Passport","FIX-PASSPORT","Test","Resolved",null,new DateTime(1980,1,1),"Unknown",null,"Duplicate fixture",unknownView.Version),ct));
            var stillUnknown=await query.Handle(new PatientAdmissionFindByIdQuery(anotherUnknown),ct);
            Assert.Equal(unknownView.IdentificationNumber,stillUnknown.IdentificationNumber);
            Assert.Equal(unknownView.WristbandCode,stillUnknown.WristbandCode);
            Assert.Equal("Pending",stillUnknown.IdentityStatus);
            var recent=await query.Handle(new PatientAdmissionWithPaginationQuery(PageNumber:1,PageSize:1),ct);
            Assert.Equal(anotherUnknown,Assert.Single(recent.Data).Guid);
            var pending=await query.Handle(new PatientAdmissionWithPaginationQuery(IdentityStatus:"Pending"),ct);
            Assert.Contains(pending.Data,x=>x.Guid==anotherUnknown);
            Assert.DoesNotContain(pending.Data,x=>x.Guid==guid);
            http.Request.Headers["UserRole"]="910003";

            // R05: the entire legacy admission workflow above runs with the nullable link absent.
            Assert.Null(view.PhysicianUserGuid);
            var master=new PhysicianMasterDataHandler(roles,auth);
            await Assert.ThrowsAsync<ForbiddenAccessException>(()=>master.Handle(new PhysicianProfilesQuery(),ct));
            var doctor=new User{Username="fixture-physician",Password="fixture-not-a-login",FirstName="Fixture",LastName="Physician"};
            var doctorRole=new Role{Name="Fixture clinical decision role",Gkey=910004,Path="/1/910004/",Level=2};
            db.AddRange(doctor,doctorRole);
            db.UserRole.Add(new UserRole{UserGUID=doctor.GUID,RoleGUID=doctorRole.GUID,OrgLocationGUID=orgA.GUID,Gkey=910004,Sign="fixture",ExpireDate=DateTime.Now.AddDays(1)});
            var permissionPaths=new[]{"/Identity/BloodRequest/Decide","/Identity/HemoMasterData/PhysicianList","/Identity/HemoMasterData/PhysicianCandidates","/Identity/HemoMasterData/PhysicianLookup","/Identity/HemoMasterData/PhysicianCreate","/Identity/HemoMasterData/PhysicianEdit"};
            for(var k=0;k<permissionPaths.Length;k++)
            {
                var endpoint=new Api{SubSystemGUID=subsystem.GUID,APITypeName="POST",DownstreamPathTemplate=permissionPaths[k],UpstreamPathTemplate=permissionPaths[k],Active=true,Title="R05 fixture "+k};
                db.Api.Add(endpoint);
                db.RoleAccess.Add(new RoleAccess{RoleGUID=k==0?doctorRole.GUID:admin.GUID,MenuGUID=menu.GUID,ApiGUID=endpoint.GUID,Gkey=920001+k,Path="/"+(920001+k)+"/",Level=1});
            }
            await db.SaveChangesAsync(ct);
            http.Request.Headers["UserRole"]="910001";
            var candidatePage=await master.Handle(new PhysicianCandidatesQuery(),ct);
            Assert.Equal(doctor.GUID,Assert.Single(candidatePage.Data).UserGuid);
            Assert.Equal(doctor.GUID,Assert.Single((await master.Handle(new PhysicianCandidatesQuery("Physician",1,1),ct)).Data).UserGuid);
            Assert.Empty((await master.Handle(new PhysicianCandidatesQuery("not-found",1,1),ct)).Data);
            var candidateSecond=await master.Handle(new PhysicianCandidatesQuery(null,2,1),ct);
            Assert.Empty(candidateSecond.Data);Assert.Equal(1,candidateSecond.TotalCount);
            await Assert.ThrowsAsync<ServiceExeption>(()=>master.Handle(new CreatePhysicianProfileCommand(actor.GUID,"NO-GRANT"),ct));
            var profileId=await master.Handle(new CreatePhysicianProfileCommand(doctor.GUID,"۱۲۳ ۴","Fixture specialty"),ct);
            await Assert.ThrowsAsync<ServiceExeption>(()=>master.Handle(new CreatePhysicianProfileCommand(doctor.GUID,"OTHER"),ct));
            Assert.Empty((await master.Handle(new PhysicianCandidatesQuery(),ct)).Data);
            var profile=Assert.Single((await master.Handle(new PhysicianProfilesQuery(),ct)).Data);
            Assert.Equal(profileId,profile.Guid);Assert.Equal("1234",profile.MedicalCouncilNumber);Assert.True(profile.Selectable);
            Assert.Equal(doctor.GUID,Assert.Single((await master.Handle(new PhysicianLookupQuery(),ct)).Data).UserGuid);
            Assert.Equal(doctor.GUID,Assert.Single((await master.Handle(new PhysicianLookupQuery("1234",1,1),ct)).Data).UserGuid);
            Assert.Empty((await master.Handle(new PhysicianLookupQuery("not-found",1,1),ct)).Data);
            Assert.Equal(profileId,Assert.Single((await master.Handle(new PhysicianProfilesQuery("1234",true,1,1),ct)).Data).Guid);
            Assert.Empty((await master.Handle(new PhysicianProfilesQuery("not-found",true,1,1),ct)).Data);

            // New clients submit a user GUID; the supplied label cannot impersonate the doctor.
            var linked=await create.Handle(command with{HisNumber="FIX-R05",Physician="untrusted label",PhysicianUserGuid=doctor.GUID},ct);
            var linkedView=await query.Handle(new PatientAdmissionFindByIdQuery(linked),ct);
            Assert.Equal("Fixture Physician",linkedView.Physician);Assert.Equal(doctor.GUID,linkedView.PhysicianUserGuid);
            Assert.Null((await query.Handle(new PatientAdmissionFindByIdQuery(guid),ct)).PhysicianUserGuid);
            await Assert.ThrowsAsync<ServiceExeption>(()=>create.Handle(command with{HisNumber="FIX-NOT-DOCTOR",PhysicianUserGuid=actor.GUID},ct));
            http.Request.Headers["UserRole"]="910002";
            Assert.Empty((await master.Handle(new PhysicianLookupQuery(),ct)).Data);
            Assert.Empty((await master.Handle(new PhysicianProfilesQuery(),ct)).Data);
            await Assert.ThrowsAsync<ServiceExeption>(()=>create.Handle(command with{HisNumber="FIX-CROSS-CENTER",PhysicianUserGuid=doctor.GUID},ct));
            await Assert.ThrowsAsync<ServiceExeption>(()=>master.Handle(new EditPhysicianProfileCommand(profileId,"1234",null,false,profile.Version),ct));
            http.Request.Headers["UserRole"]="910001";
            await master.Handle(new EditPhysicianProfileCommand(profileId,"1234","Updated",false,profile.Version),ct);
            var inactive=Assert.Single((await master.Handle(new PhysicianProfilesQuery(),ct)).Data);
            Assert.False(inactive.Active);Assert.False(inactive.Selectable);
            Assert.Empty((await master.Handle(new PhysicianLookupQuery(),ct)).Data);
            await Assert.ThrowsAsync<ServiceExeption>(()=>master.Handle(new EditPhysicianProfileCommand(profileId,"1234",null,true,profile.Version),ct));
            await Assert.ThrowsAsync<ServiceExeption>(()=>create.Handle(command with{HisNumber="FIX-INACTIVE",PhysicianUserGuid=doctor.GUID},ct));

            // Legacy updates with the same snapshot preserve the link, even when no longer selectable.
            await update.Handle(new UpdateAdmissionCommand(linked,"Updated ward","2",linkedView.Physician,null,null,null,linkedView.Version),ct);
            var preserved=await query.Handle(new PatientAdmissionFindByIdQuery(linked),ct);
            Assert.Equal(doctor.GUID,preserved.PhysicianUserGuid);
            Assert.Equal("Fixture Physician",preserved.Physician);
            await Assert.ThrowsAsync<ServiceExeption>(()=>update.Handle(new UpdateAdmissionCommand(linked,"Stale","1","Other",null,null,null,linkedView.Version),ct));
            await update.Handle(new UpdateAdmissionCommand(linked,"Updated ward","2","Legacy physician",null,null,null,preserved.Version),ct);
            var detached=await query.Handle(new PatientAdmissionFindByIdQuery(linked),ct);
            Assert.Null(detached.PhysicianUserGuid);Assert.Equal("Legacy physician",detached.Physician);
            await Assert.ThrowsAsync<ServiceExeption>(()=>update.Handle(new UpdateAdmissionCommand(linked,"Updated ward","2","Fake",null,null,null,detached.Version,doctor.GUID),ct));
            Assert.Equal("Legacy physician",(await query.Handle(new PatientAdmissionFindByIdQuery(linked),ct)).Physician);
            await master.Handle(new EditPhysicianProfileCommand(profileId,"1234","Updated",true,inactive.Version),ct);
            var again=Assert.Single((await master.Handle(new PhysicianLookupQuery(),ct)).Data);
            Assert.Equal(doctor.GUID,again.UserGuid);
            await update.Handle(new UpdateAdmissionCommand(linked,"Updated ward","2","Fake",null,null,null,detached.Version,doctor.GUID),ct);
            Assert.Equal("Fixture Physician",(await query.Handle(new PatientAdmissionFindByIdQuery(linked),ct)).Physician);

            // A caller allowed to edit admission is not automatically granted physician lookup.
            var physicianLookupApi=await db.Api.SingleAsync(x=>x.DownstreamPathTemplate=="/Identity/HemoMasterData/PhysicianLookup",ct);
            physicianLookupApi.Active=false;await db.SaveChangesAsync(ct);
            await Assert.ThrowsAsync<ForbiddenAccessException>(()=>create.Handle(command with{HisNumber="FIX-NO-PHYSICIAN-GRANT",PhysicianUserGuid=doctor.GUID},ct));
            var legacyWithoutGrant=await create.Handle(command with{HisNumber="FIX-LEGACY-NO-GRANT"},ct);
            var legacyWithoutGrantView=await query.Handle(new PatientAdmissionFindByIdQuery(legacyWithoutGrant),ct);
            await Assert.ThrowsAsync<ForbiddenAccessException>(()=>update.Handle(new UpdateAdmissionCommand(legacyWithoutGrant,"Fixture","1","Fake",null,null,null,legacyWithoutGrantView.Version,doctor.GUID),ct));
            var historical=await query.Handle(new PatientAdmissionFindByIdQuery(linked),ct);
            await update.Handle(new UpdateAdmissionCommand(linked,historical.Ward,historical.BedNumber,historical.Physician,null,null,"Historical edit",historical.Version,doctor.GUID),ct);
            Assert.Equal(doctor.GUID,(await query.Handle(new PatientAdmissionFindByIdQuery(linked),ct)).PhysicianUserGuid);
            physicianLookupApi.Active=true;await db.SaveChangesAsync(ct);

            // R05-02: explicit per-operation grants, immutable hierarchy, server-resolved labels.
            var care=new CareLocationHandler(roles,auth);
            await Assert.ThrowsAsync<ForbiddenAccessException>(()=>care.Handle(new CareLocationListQuery("Ward"),ct));
            var carePaths=new[]{"CareLocationList","CareLocationCreate","CareLocationEdit","CareBedLookup"};
            for(var k=0;k<carePaths.Length;k++)
            {
                var path="/Identity/HemoMasterData/"+carePaths[k];
                var endpoint=new Api{SubSystemGUID=subsystem.GUID,APITypeName="POST",DownstreamPathTemplate=path,UpstreamPathTemplate=path,Active=true,Title="Care fixture "+k};
                db.Api.Add(endpoint);db.RoleAccess.Add(new RoleAccess{RoleGUID=admin.GUID,MenuGUID=menu.GUID,ApiGUID=endpoint.GUID,Gkey=930001+k,Path="/"+(930001+k)+"/",Level=1});
            }
            await db.SaveChangesAsync(ct);
            var ward=await care.Handle(new CareLocationCreateCommand("Ward","Ward A"),ct);
            await Assert.ThrowsAsync<ServiceExeption>(()=>care.Handle(new CareLocationCreateCommand("Ward"," Ward A "),ct));
            var room=await care.Handle(new CareLocationCreateCommand("Room","Room A",ward),ct);
            var bed=await care.Handle(new CareLocationCreateCommand("Bed","01",room),ct);
            var secondRoom=await care.Handle(new CareLocationCreateCommand("Room","Room B",ward),ct);
            var secondBed=await care.Handle(new CareLocationCreateCommand("Bed","01",secondRoom),ct);
            Assert.NotEqual(bed,secondBed);
            await Assert.ThrowsAsync<ServiceExeption>(()=>care.Handle(new CareLocationCreateCommand("Bed","01",room),ct));
            Assert.Equal(bed,Assert.Single((await care.Handle(new CareBedLookupQuery(RoomGuid:room),ct)).Data).BedGuid);
            Assert.Equal(2,(await care.Handle(new CareBedLookupQuery(Search:"Ward A",PageSize:1),ct)).TotalCount);
            Assert.Empty((await care.Handle(new CareBedLookupQuery(Search:"missing"),ct)).Data);
            var careAdmission=await create.Handle(command with{HisNumber="FIX-CARE",Ward="untrusted ward",BedNumber="untrusted bed",BedGuid=bed},ct);
            var careView=await query.Handle(new PatientAdmissionFindByIdQuery(careAdmission),ct);
            Assert.Equal(bed,careView.BedGuid);Assert.Equal("Ward A",careView.Ward);Assert.Equal("Room A",careView.RoomName);Assert.Equal("01",careView.BedNumber);
            Assert.Null((await query.Handle(new PatientAdmissionFindByIdQuery(guid),ct)).BedGuid);
            http.Request.Headers["UserRole"]="910002";
            Assert.Empty((await care.Handle(new CareLocationListQuery("Ward"),ct)).Data);
            Assert.Empty((await care.Handle(new CareBedLookupQuery(),ct)).Data);
            await Assert.ThrowsAsync<ServiceExeption>(()=>care.Handle(new CareLocationCreateCommand("Room","Cross",ward),ct));
            await Assert.ThrowsAsync<ServiceExeption>(()=>create.Handle(command with{HisNumber="FIX-CARE-CROSS",BedGuid=bed},ct));
            http.Request.Headers["UserRole"]="910001";
            var wardRow=Assert.Single((await care.Handle(new CareLocationListQuery("Ward"),ct)).Data);
            await care.Handle(new CareLocationEditCommand("Ward",ward,"Ward renamed",false,wardRow.Version),ct);
            await Assert.ThrowsAsync<ServiceExeption>(()=>care.Handle(new CareLocationEditCommand("Ward",ward,"Stale",true,wardRow.Version),ct));
            Assert.Empty((await care.Handle(new CareBedLookupQuery(),ct)).Data);
            Assert.False(Assert.Single((await care.Handle(new CareLocationListQuery("Bed",ParentGuid:room),ct)).Data).Selectable);
            await Assert.ThrowsAsync<ServiceExeption>(()=>care.Handle(new CareLocationCreateCommand("Bed","02",room),ct));
            await Assert.ThrowsAsync<ServiceExeption>(()=>create.Handle(command with{HisNumber="FIX-CARE-INACTIVE",BedGuid=secondBed},ct));
            await update.Handle(new UpdateAdmissionCommand(careAdmission,careView.Ward,careView.BedNumber,careView.Physician,null,null,"legacy edit",careView.Version),ct);
            var saved=await query.Handle(new PatientAdmissionFindByIdQuery(careAdmission),ct);
            Assert.Equal(bed,saved.BedGuid);Assert.Equal("Ward A",saved.Ward);Assert.Equal("Room A",saved.RoomName);
            await update.Handle(new UpdateAdmissionCommand(careAdmission,"Legacy ward","Manual bed",saved.Physician,null,null,null,saved.Version),ct);
            var manual=await query.Handle(new PatientAdmissionFindByIdQuery(careAdmission),ct);
            Assert.Null(manual.BedGuid);Assert.Null(manual.RoomName);Assert.Equal("Legacy ward",manual.Ward);
            var locations=new AdmissionLocationHistoryHandler(roles,auth);
            var events=await locations.Handle(new AdmissionLocationHistoryQuery(careAdmission),ct);
            Assert.Equal(2,events.TotalCount);
            var changed=events.Data.Single(x=>x.Action=="Changed");
            Assert.Equal(bed,changed.PreviousBedGuid);Assert.Equal("Ward A",changed.PreviousWard);
            Assert.Equal("Room A",changed.PreviousRoomName);Assert.Equal("01",changed.PreviousBedNumber);
            Assert.Null(changed.BedGuid);Assert.Null(changed.RoomName);Assert.Equal("Manual bed",changed.BedNumber);
            Assert.Equal(actor.GUID,changed.ActorUserGuid);Assert.Equal(admin.GUID,changed.ActorRoleGuid);
            var initial=events.Data.Single(x=>x.Action=="Initial");
            Assert.Null(initial.PreviousWard);Assert.Equal(bed,initial.BedGuid);
            Assert.Equal(2,(await locations.Handle(new AdmissionLocationHistoryQuery(careAdmission,PageSize:1),ct)).TotalCount);
            Assert.Single((await locations.Handle(new AdmissionLocationHistoryQuery(careAdmission,PageSize:1),ct)).Data);
            await Assert.ThrowsAsync<ServiceExeption>(()=>update.Handle(new UpdateAdmissionCommand(careAdmission,"Stale","Stale",manual.Physician,null,null,null,saved.Version),ct));
            Assert.Equal(2,(await locations.Handle(new AdmissionLocationHistoryQuery(careAdmission),ct)).TotalCount);
            Assert.Equal(2,(await locations.Handle(new AdmissionLocationHistoryQuery(guid),ct)).TotalCount);
            http.Request.Headers["UserRole"]="910002";
            await Assert.ThrowsAsync<ServiceExeption>(()=>locations.Handle(new AdmissionLocationHistoryQuery(careAdmission),ct));
            http.Request.Headers["UserRole"]="910003";
            await Assert.ThrowsAsync<ForbiddenAccessException>(()=>locations.Handle(new AdmissionLocationHistoryQuery(careAdmission),ct));
            http.Request.Headers["UserRole"]="910003";
            await Assert.ThrowsAsync<ForbiddenAccessException>(()=>care.Handle(new CareBedLookupQuery(),ct));
            await Assert.ThrowsAsync<ForbiddenAccessException>(()=>care.Handle(new CareLocationCreateCommand("Ward","Denied"),ct));
            var catalogs=new ReferenceCatalogHandler(roles,auth);
            await Assert.ThrowsAsync<ForbiddenAccessException>(()=>catalogs.Handle(new InsuranceLookupQuery(),ct));
            http.Request.Headers["UserRole"]="910001";
            var refPaths=new[]{"ReferenceCatalogList","ReferenceCatalogCreate","ReferenceCatalogEdit","InsuranceLookup"};
            for(var k=0;k<refPaths.Length;k++){
                var path="/Identity/HemoMasterData/"+refPaths[k];
                var endpoint=new Api{SubSystemGUID=subsystem.GUID,APITypeName="POST",DownstreamPathTemplate=path,UpstreamPathTemplate=path,Active=true,Title="Reference fixture "+k};
                db.Api.Add(endpoint);db.RoleAccess.Add(new RoleAccess{RoleGUID=admin.GUID,MenuGUID=menu.GUID,ApiGUID=endpoint.GUID,Gkey=940001+k,Path="/"+(940001+k)+"/",Level=1});
            }
            await db.SaveChangesAsync(ct);
            var insurance=await catalogs.Handle(new ReferenceCatalogCreateCommand("Insurance","Fixture insurance"),ct);
            await Assert.ThrowsAsync<ServiceExeption>(()=>catalogs.Handle(new ReferenceCatalogCreateCommand("Insurance"," Fixture insurance "),ct));
            await catalogs.Handle(new ReferenceCatalogCreateCommand("SupplySource","Fixture insurance"),ct);
            Assert.Equal(insurance,Assert.Single((await catalogs.Handle(new InsuranceLookupQuery(),ct)).Data).Guid);
            Assert.Equal(1,(await catalogs.Handle(new ReferenceCatalogListQuery("Insurance",Search:"Fixture",PageSize:1),ct)).TotalCount);
            var insured=await create.Handle(command with{HisNumber="FIX-INS",Insurance="Untrusted",InsuranceGuid=insurance},ct);
            var insuranceView=await query.Handle(new PatientAdmissionFindByIdQuery(insured),ct);
            Assert.Equal(insurance,insuranceView.InsuranceGuid);Assert.Equal("Fixture insurance",insuranceView.Insurance);
            http.Request.Headers["UserRole"]="910002";
            Assert.Empty((await catalogs.Handle(new InsuranceLookupQuery(),ct)).Data);
            await Assert.ThrowsAsync<ServiceExeption>(()=>create.Handle(command with{HisNumber="FIX-INS-CROSS",InsuranceGuid=insurance},ct));
            http.Request.Headers["UserRole"]="910001";
            var insuranceRow=Assert.Single((await catalogs.Handle(new ReferenceCatalogListQuery("Insurance"),ct)).Data);
            await catalogs.Handle(new ReferenceCatalogEditCommand("Insurance",insurance,"Renamed fixture insurance",false,insuranceRow.Version),ct);
            await Assert.ThrowsAsync<ServiceExeption>(()=>catalogs.Handle(new ReferenceCatalogEditCommand("Insurance",insurance,"Stale",true,insuranceRow.Version),ct));
            Assert.Empty((await catalogs.Handle(new InsuranceLookupQuery(),ct)).Data);
            await Assert.ThrowsAsync<ServiceExeption>(()=>create.Handle(command with{HisNumber="FIX-INS-INACTIVE",InsuranceGuid=insurance},ct));
            await update.Handle(new UpdateAdmissionCommand(insured,insuranceView.Ward,insuranceView.BedNumber,insuranceView.Physician,null,insuranceView.Insurance,"unchanged",insuranceView.Version),ct);
            var sameInsurance=await query.Handle(new PatientAdmissionFindByIdQuery(insured),ct);
            Assert.Equal(insurance,sameInsurance.InsuranceGuid);Assert.Equal("Fixture insurance",sameInsurance.Insurance);
            await update.Handle(new UpdateAdmissionCommand(insured,sameInsurance.Ward,sameInsurance.BedNumber,sameInsurance.Physician,null,"Manual insurance",null,sameInsurance.Version),ct);
            Assert.Null((await query.Handle(new PatientAdmissionFindByIdQuery(insured),ct)).InsuranceGuid);
        }
        finally {await db.Database.EnsureDeletedAsync(ct);}
    }
}
