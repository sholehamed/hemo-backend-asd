using System.Globalization;
using System.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.FileProviders;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Application.Common.Interfaces;
using Application.Common.Utility.Security;
using Application.Core.BloodRequest_core;
using Application.Core.BloodBank_core;
using Application.Core.Hemovigilance_core;
using Application.Core.Quality_core;
using Application.Core.Transfusion_core;
using Application.Core.Transfusion_core.Queries;
using Application.Core.PatientAdmission_core.Commands.CreatePatientAdmission;
using Application.Core.PatientAdmission_core.Commands.ReviewAdmission;
using Application.Repository.Services;
using Domain.Common;
using Domain.Entities;
using Infrastructure.Data;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using web.Infrastructure;
using Xunit;
using Xunit.Abstractions;

namespace Hemo.Admission.Tests;

// Never runs company Program or its hard-coded database/external integrations.
// Real endpoint classes, application DI, JWT bearer validation, token store and SQL.
public class IsolatedHttpAcceptanceTests(ITestOutputHelper output)
{
    private sealed class Audit(AuthService auth):SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData e,InterceptionResult<int> result,CancellationToken ct=default)
        {
            foreach(var row in e.Context!.ChangeTracker.Entries<BaseEntity>())
            {
                if(row.State==EntityState.Added)row.Entity.Created=DateTime.UtcNow;
                if(row.Entity is AuditedEntity a && row.State is EntityState.Added or EntityState.Modified)
                {
                    if(row.State==EntityState.Added){a.CreatedBy=auth.GetUserGUID();a.CreatedByIP="test";}
                    a.LastModified=DateTime.UtcNow;a.LastModifiedBy=auth.GetUserGUID();a.LastModifiedByIP="test";
                }
            }
            return ValueTask.FromResult(result);
        }
    }

    [Fact]
    [Trait("Category","SqlServer")]
    public async Task ActualHttpEndpointsValidateTokensPermissionsAndAdmissionRequestWorkflow()
    {
        var connection=Environment.GetEnvironmentVariable("HEMO_TEST_SQL");
        Assert.False(string.IsNullOrWhiteSpace(connection));
        var cs=new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(connection);
        // Fail before connection unless the SQL target is explicitly loopback.
        Assert.Contains(cs.DataSource.ToLowerInvariant(),new[]{"localhost","localhost,1433","127.0.0.1","127.0.0.1,1433","tcp:localhost,1433","tcp:127.0.0.1,1433"});
        cs.InitialCatalog="Hemo_HTTP_"+Guid.NewGuid().ToString("N");
        var key=new SymmetricSecurityKey(RandomNumberGenerator.GetBytes(64));
        const string issuer="hemo-isolated-http-test",audience="hemo-test";
        var builder=WebApplication.CreateBuilder(new WebApplicationOptions{EnvironmentName="Testing",Args=Array.Empty<string>()});
        builder.Logging.ClearProviders();
        var browserScript=Environment.GetEnvironmentVariable("HEMO_BROWSER_SCRIPT");
        var browserRoot=Environment.GetEnvironmentVariable("HEMO_BROWSER_DIST");
        var browserEnabled=!string.IsNullOrWhiteSpace(browserScript)||!string.IsNullOrWhiteSpace(browserRoot);
        if(browserEnabled)
        {
            Assert.True(File.Exists(browserScript),"Browser runner is required.");
            Assert.True(Directory.Exists(browserRoot)&&File.Exists(Path.Combine(browserRoot!,"index.html")),"Built Angular browser directory is required.");
        }
        // CI builds Angular with this loopback-only, non-privileged port. Normal HTTP tests keep a dynamic port.
        builder.WebHost.ConfigureKestrel(o=>o.Listen(IPAddress.Loopback,browserEnabled?18002:0));
        builder.Configuration["ExternalServices:Shahkar:Enabled"]="false";
        builder.Configuration["ExternalServices:Sabtahval:Enabled"]="false";
        builder.Configuration["ExternalServices:Sms:Enabled"]="false";
        builder.AddApplicationServices();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<Audit>();
        builder.Services.AddScoped<DispatchDomainEventsInterceptor>();
        builder.Services.AddDbContext<ApplicationDbContext>((sp,o)=>o.UseSqlServer(cs.ConnectionString)
            .AddInterceptors(sp.GetRequiredService<Audit>(),sp.GetRequiredService<DispatchDomainEventsInterceptor>()));
        builder.Services.AddScoped<IApplicationDbContext>(sp=>sp.GetRequiredService<ApplicationDbContext>());
        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o=>
        {
            o.MapInboundClaims=false;
            o.TokenValidationParameters=new TokenValidationParameters{
                ValidIssuer=issuer,ValidAudience=audience,IssuerSigningKey=key,
                ValidateIssuer=true,ValidateAudience=true,ValidateIssuerSigningKey=true,ValidateLifetime=true,ClockSkew=TimeSpan.Zero};
        });
        builder.Services.AddAuthorization();
        builder.Services.AddProblemDetails();
        builder.Services.AddExceptionHandler<CustomExceptionHandler>();
        await using var app=builder.Build();
        app.UseExceptionHandler();
        // Surface unexpected routing/pipeline exceptions in the test output, without logging headers or tokens.
        app.Use(async (context,next)=>
        {
            try { await next(context); }
            catch(Exception ex) { output.WriteLine(ex.ToString()); throw; }
        });
        using var browserFiles=browserEnabled?new PhysicalFileProvider(browserRoot!):null;
        if(browserEnabled)app.UseStaticFiles(new StaticFileOptions{FileProvider=browserFiles});
        app.UseRouting();
        app.UseAuthentication();
        app.UseAuthorization();
        new Web.Endpoints.PatientAdmission().Map(app);
        new Web.Endpoints.BloodRequest().Map(app);
        new Web.Endpoints.BloodBank().Map(app);
        new Web.Endpoints.Transfusion().Map(app);
        new Web.Endpoints.Hemovigilance().Map(app);
        new Web.Endpoints.HemoQuality().Map(app);
        new Web.Endpoints.HemoMasterData().Map(app);
        new Web.Endpoints.HemoSession().Map(app);
        new Web.Endpoints.RoleAccess().Map(app);
        new Web.Endpoints.Role().Map(app);
        new Web.Endpoints.Menu().Map(app);
        new Web.Endpoints.MenuApi().Map(app);
        new Web.Endpoints.User().Map(app);
        new Web.Endpoints.UserRole().Map(app);
        new Web.Endpoints.UserInvite().Map(app);
        new Web.Endpoints.OrgLocation().Map(app);
        new Web.Endpoints.Api().Map(app);
        new Web.Endpoints.SubSystem().Map(app);
        new Web.Endpoints.OrgLocationType().Map(app);
        // Materialize real route metadata before any network request. The framework requires globally unique names.
        var endpoints=((IEndpointRouteBuilder)app).DataSources.SelectMany(s=>s.Endpoints).OfType<RouteEndpoint>().ToArray();
        var names=endpoints.Select(e=>e.Metadata.GetMetadata<IEndpointNameMetadata>()?.EndpointName).Where(n=>n!=null).ToArray();
        Assert.Equal(names.Length,names.Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(156,names.Count(n=>n!.StartsWith("HEMO.",StringComparison.Ordinal)));
        var typeLookup=Assert.Single(endpoints.Where(e=>e.Metadata.GetMetadata<IEndpointNameMetadata>()?.EndpointName=="HEMO.MasterData.AdmissionTypeLookup"));
        Assert.Equal("/Identity/HemoMasterData/AdmissionTypeLookup",("/"+typeLookup.RoutePattern.RawText!.TrimStart('/')));
        Assert.Contains("POST",typeLookup.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods);
        Assert.Equal(endpoints.Length,endpoints.SelectMany(e=>e.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods.Select(m=>m+" "+e.RoutePattern.RawText)).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        if(browserEnabled)
        {
            // Original template endpoint groups are mapped above.
            app.MapFallback(async context=>
            {
                // The original Angular template uses /Identity/UserManagement/... as UI routes.
                // Permit HTML navigation only to this explicitly tested page, never unknown API calls.
                var uiNavigation=HttpMethods.IsGet(context.Request.Method)&&
                    (string.Equals(context.Request.Path.Value,HemoAdminIamSeed.Roles,StringComparison.OrdinalIgnoreCase)||
                     string.Equals(context.Request.Path.Value,HemoAdminIamSeed.Users,StringComparison.OrdinalIgnoreCase)||
                     string.Equals(context.Request.Path.Value,HemoAdminIamSeed.CreateUser,StringComparison.OrdinalIgnoreCase)||
                     new[]{HemoAdminIamSeed.Invites,HemoAdminIamSeed.CreateInvite,HemoAdminIamSeed.Menus,HemoAdminIamSeed.Apis,HemoAdminIamSeed.MenuApis,HemoAdminIamSeed.Subsystems,HemoAdminIamSeed.Organizations,HemoAdminIamSeed.OrganizationTypes}
                         .Contains(context.Request.Path.Value,StringComparer.OrdinalIgnoreCase))&&
                    context.Request.Headers.Accept.ToString().Contains("text/html",StringComparison.OrdinalIgnoreCase);
                if(!uiNavigation&&(context.Request.Path.StartsWithSegments("/Identity")||context.Request.Path.StartsWithSegments("/captchaendpoint")))
                {context.Response.StatusCode=404;return;}
                context.Response.ContentType="text/html; charset=utf-8";
                await context.Response.SendFileAsync(Path.Combine(browserRoot!,"index.html"));
            });
        }
        var actors=new Dictionary<string,(Guid User,long Role,Guid TokenKey)>();
        var started=false;
        try
        {
            using(var scope=app.Services.CreateScope())
            {
                var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                await db.Database.MigrateAsync();
                var accounts=HemoDemoSeed.DemoAccounts(true,true,true,true,true).Append(HemoDemoSeed.DashboardManager).Append(HemoMasterDataDemoSeed.Admin);
                var settings=accounts.ToDictionary(a=>"HemoSeed:Passwords:"+a.Key,a=>(string?)("T!"+Guid.NewGuid().ToString("N")));
                settings["HemoSeed:IncludeR02Pages"]="true";
                settings["HemoSeed:IncludeDashboardSamples"]="true";
                settings["HemoSeed:IncludeAdmin"]="true";
                settings["HemoSeed:IncludeCareLocations"]="true";
                settings["HemoSeed:IncludeReferenceCatalogs"]="true";
                await HemoDemoSeed.ApplyAsync(db,new ConfigurationBuilder().AddInMemoryCollection(settings).Build(),CancellationToken.None);
                var users=await db.UserRole.AsNoTracking().Include(x=>x.User).ToListAsync();
                Assert.Equal(16,users.Count);
                var service=scope.ServiceProvider.GetRequiredService<UserService>();
                foreach(var u in users)
                {
                    // Actual company in-memory token registry; no password/Captcha login simulated.
                    var token=service.SetTokenKey(new SystemSetting{TokenExpireSeconds=900,RefreshTokenExpireSeconds=300},u.UserGUID,true);
                    actors.Add(u.User.Username,(u.UserGUID,u.Gkey,token.TokenKey));
                }
            }
            await app.StartAsync();started=true;
            using var client=new HttpClient{BaseAddress=new Uri(app.Urls.Single()),Timeout=TimeSpan.FromSeconds(60)};
            string Token(string actor,bool expired=false,bool unknownKey=false,bool expiredClaim=false)
            {
                var a=actors[actor];
                var claims=new[]{new Claim("Id",a.User.ToString()),new Claim("UserRoles",a.Role.ToString(CultureInfo.InvariantCulture)),
                    new Claim("TokenKey",(unknownKey?Guid.NewGuid():a.TokenKey).ToString()),
                    new Claim("ExpireDate",DateTime.Now.AddMinutes(expiredClaim?-2:10).ToString(CultureInfo.CurrentCulture))};
                var jwt=new JwtSecurityToken(issuer,audience,claims,DateTime.UtcNow.AddMinutes(-5),
                    DateTime.UtcNow.AddMinutes(expired?-1:10),new SigningCredentials(key,SecurityAlgorithms.HmacSha512));
                return new JwtSecurityTokenHandler().WriteToken(jwt);
            }
            void Actor(string name,bool expired=false,bool unknownKey=false,bool expiredClaim=false)
            {
                client.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Bearer",Token(name,expired,unknownKey,expiredClaim));
                client.DefaultRequestHeaders.Remove("UserRole");
                client.DefaultRequestHeaders.Add("UserRole",actors[name].Role.ToString(CultureInfo.InvariantCulture));
            }
            async Task<JsonElement> Json(HttpResponseMessage response,HttpStatusCode expected=HttpStatusCode.OK)
            {
                using(response)
                {
                    var body=await response.Content.ReadAsStringAsync();
                    Assert.True(response.StatusCode==expected,$"Expected {expected}, received {response.StatusCode} for {response.RequestMessage?.RequestUri?.AbsolutePath}: {body}");
                    return JsonDocument.Parse(body).RootElement.Clone();
                }
            }
            async Task Expect(HttpResponseMessage response,HttpStatusCode expected)
            {
                using(response)Assert.True(response.StatusCode==expected,$"Expected {expected}, received {response.StatusCode} for {response.RequestMessage?.RequestUri?.AbsolutePath}: {await response.Content.ReadAsStringAsync()}");
            }
            const string admission="/Identity/PatientAdmission",requests="/Identity/BloodRequest",manager="hemo.dashboard.manager";
            var modules=new[]{"PatientAdmission","BloodRequest","BloodBank","Transfusion","Hemovigilance","HemoQuality"};
            foreach(var module in modules)await Expect(await client.GetAsync("/Identity/"+module+"/Capabilities"),HttpStatusCode.Unauthorized);
            Actor(manager,expired:true);await Expect(await client.GetAsync(admission+"/Capabilities"),HttpStatusCode.Unauthorized);
            Actor(manager,unknownKey:true);await Expect(await client.GetAsync(admission+"/Capabilities"),HttpStatusCode.Unauthorized);
            Actor(manager,expiredClaim:true);await Expect(await client.GetAsync(admission+"/Capabilities"),HttpStatusCode.Unauthorized);
            Actor(manager);
            foreach(var module in modules)
            {
                var capabilities=await Json(await client.GetAsync("/Identity/"+module+"/Capabilities"));
                var flags=module=="HemoQuality"?capabilities.GetProperty("permissions"):capabilities;
                Assert.True(flags.GetProperty("stats").GetBoolean());
                await Json(await client.PostAsJsonAsync("/Identity/"+module+"/Stats",new{}));
            }
            await Json(await client.PostAsJsonAsync("/Identity/HemoQuality/EquipmentStats",new{}));
            Assert.True((await Json(await client.PostAsJsonAsync("/Identity/RoleAccess/CheckPagePermission",new{Menu="/hemo/dashboard"}))).GetBoolean());
            Assert.False((await Json(await client.PostAsJsonAsync("/Identity/RoleAccess/CheckPagePermission",new{Menu="/admission/new"}))).GetBoolean());
            foreach(var path in new[]{admission+"/BindPaging",requests+"/BindPaging","/Identity/BloodBank/Inventory","/Identity/Transfusion/List","/Identity/Hemovigilance/List","/Identity/HemoQuality/EquipmentList","/Identity/HemoQuality/QcList"})
                await Expect(await client.PostAsJsonAsync(path,new{}),HttpStatusCode.Forbidden);
            client.DefaultRequestHeaders.Remove("UserRole");
            client.DefaultRequestHeaders.Add("UserRole",actors["hemo.admission"].Role.ToString(CultureInfo.InvariantCulture));
            await Expect(await client.PostAsJsonAsync(admission+"/BindPaging",new{}),HttpStatusCode.BadRequest);

            Actor("hemo.admission");
            var input=new CreatePatientAdmissionCommand{IdentificationType="Unknown",FirstName="Synthetic",LastName="HTTP",HisNumber="FIX-HTTP-01",Ward="Fixture",BedNumber="1",Physician="Fixture"};
            var id=(await Json(await client.PostAsJsonAsync(admission,input),HttpStatusCode.Created)).GetGuid();
            Assert.NotEqual(Guid.Empty,id);
            var detail=await Json(await client.GetAsync(admission+"/"+id));
            Assert.Equal("FIX-HTTP-01",detail.GetProperty("hisNumber").GetString());
            var version=detail.GetProperty("version").GetBytesFromBase64();
            var identity=new ReviewAdmissionCommand(id,"Identity","Verified",31,null,version);
            await Expect(await client.PostAsJsonAsync(admission+"/Review",identity),HttpStatusCode.NoContent);
            await Expect(await client.PostAsJsonAsync(admission+"/Review",identity),HttpStatusCode.BadRequest);
            detail=await Json(await client.GetAsync(admission+"/"+id));
            Assert.Equal("Verified",detail.GetProperty("identityStatus").GetString());
            await Expect(await client.PostAsJsonAsync(admission+"/Review",new ReviewAdmissionCommand(id,"History","Reviewed",0,"Synthetic fixture",detail.GetProperty("version").GetBytesFromBase64())),HttpStatusCode.NoContent);
            await Expect(await client.PostAsJsonAsync(admission,input),HttpStatusCode.BadRequest);
            Actor("hemo.nurse");
            var requestInput=new RequestInput(id,Guid.NewGuid(),"General","Routine",new(){new("RBC",1)},new(ClinicalIndication:"Synthetic fixture only"));
            var req=(await Json(await client.PostAsJsonAsync(requests+"/Nurse",requestInput),HttpStatusCode.Created)).GetGuid();
            var draft=await Json(await client.GetAsync(requests+"/"+req));
            await Expect(await client.PostAsJsonAsync(requests+"/Submit",new DecisionInput(req,draft.GetProperty("version").GetBytesFromBase64(),"Submit")),HttpStatusCode.NoContent);
            Actor("hemo.doctor");
            var submitted=await Json(await client.GetAsync(requests+"/"+req));
            await Expect(await client.PostAsJsonAsync(requests+"/Decide",new DecisionInput(req,submitted.GetProperty("version").GetBytesFromBase64(),"Approve",null,new("Fixture","Fixture","FIX-ONLY",null,true))),HttpStatusCode.NoContent);
            Actor("hemo.bloodbank");
            var bankRequest=await Json(await client.GetAsync(requests+"/Bank/"+req));
            Assert.Equal("AwaitingBank",bankRequest.GetProperty("request").GetProperty("status").GetString());

            // R03-02: continue the SAME request through the real equipment, bank and transfusion endpoints.
            // All measurements and labels below are synthetic fixtures, not clinical recommendations.
            const string equipmentApi="/Identity/HemoQuality",bankApi="/Identity/BloodBank",transferApi="/Identity/Transfusion";
            var jsonOptions=new JsonSerializerOptions(JsonSerializerDefaults.Web);
            T Read<T>(JsonElement value)=>value.Deserialize<T>(jsonOptions)!;
            Actor("hemo.admission");
            var active=await Json(await client.GetAsync(admission+"/"+id));
            var prematureClearance=new ReviewAdmissionCommand(id,"Clearance","Ready",31,"Synthetic fixture",active.GetProperty("version").GetBytesFromBase64());
            await Expect(await client.PostAsJsonAsync(admission+"/Review",prematureClearance),HttpStatusCode.BadRequest);
            Assert.Equal("Active",(await Json(await client.GetAsync(admission+"/"+id))).GetProperty("status").GetString());

            const string equipmentCode="FIX-HTTP-FRIDGE",unitCode="FIX-HTTP-U1";
            Actor("hemo.equipment.tech");
            var equipment=(await Json(await client.PostAsJsonAsync(equipmentApi+"/EquipmentCreate",
                new EquipmentInput(equipmentCode,"Synthetic fridge","Refrigerator","Fixture model","Fixture ward")))).GetGuid();
            async Task<EquipmentDetail> Equipment()=>Read<EquipmentDetail>(await Json(await client.GetAsync(equipmentApi+"/EquipmentDetail/"+equipment)));
            var e=await Equipment();
            Assert.Equal("Hold",e.Equipment.Status);
            var now=DateTimeOffset.UtcNow;
            var receive=new ReceiveUnit(unitCode,"RBC","O+",null,"Synthetic supplier",equipmentCode,now.AddMinutes(-1),now.AddDays(1));
            Actor("hemo.bloodbank");
            await Expect(await client.PostAsJsonAsync(bankApi+"/Receive",receive),HttpStatusCode.BadRequest);
            Actor("hemo.equipment.reviewer");
            await Expect(await client.PostAsJsonAsync(equipmentApi+"/EquipmentRelease",new EquipmentActionInput(equipment,e.Equipment.Version,"Synthetic premature release","FIX")),HttpStatusCode.BadRequest);
            Actor("hemo.equipment.tech");
            e=await Equipment();
            await Expect(await client.PostAsJsonAsync(equipmentApi+"/EquipmentService",new ServiceInput(equipment,e.Equipment.Version,"Calibration",DateTimeOffset.UtcNow,DateTimeOffset.UtcNow.AddDays(1),"FIX","Synthetic provider","Accepted","Synthetic checks","Synthetic only")),HttpStatusCode.NoContent);
            Actor("hemo.equipment.reviewer");e=await Equipment();
            await Expect(await client.PostAsJsonAsync(equipmentApi+"/EquipmentRelease",new EquipmentActionInput(equipment,e.Equipment.Version,"Synthetic independent review","FIX")),HttpStatusCode.NoContent);
            Assert.Equal("Operational",(await Equipment()).Equipment.Status);
            Actor("hemo.equipment.tech");e=await Equipment();
            Assert.NotEqual(Guid.Empty,(await Json(await client.PostAsJsonAsync(equipmentApi+"/EquipmentTemperature",new EquipmentTemperatureInput(equipment,e.Equipment.Version,DateTimeOffset.UtcNow,"Morning",0m,-1m,1m,true,true,true,"Acceptable","Synthetic observation")))).GetGuid());

            Actor("hemo.bloodbank");
            var unit=(await Json(await client.PostAsJsonAsync(bankApi+"/Receive",receive),HttpStatusCode.Created)).GetGuid();
            await Expect(await client.PostAsJsonAsync(bankApi+"/Receive",receive),HttpStatusCode.BadRequest);
            async Task<UnitDetail> Unit()=>Read<UnitDetail>(await Json(await client.GetAsync(bankApi+"/Unit/"+unit)));
            async Task BankAction(string action,Guid? request=null,byte[]? requestVersion=null,HttpStatusCode expected=HttpStatusCode.NoContent)
            {
                var snapshot=await Unit();
                await Expect(await client.PostAsJsonAsync(bankApi+"/"+action,new UnitAction(unit,snapshot.Unit.Version,action,request,requestVersion,"Synthetic action")),expected);
            }
            Assert.Equal("ReceivedHold",(await Unit()).Unit.Status);
            var requestVersion=bankRequest.GetProperty("version").GetBytesFromBase64();
            await BankAction("Reserve",req,requestVersion,HttpStatusCode.BadRequest);
            Actor("hemo.bank.supervisor");await BankAction("Inspect");
            Assert.Equal("Available",(await Unit()).Unit.Status);
            Actor("hemo.bloodbank");
            bankRequest=await Json(await client.GetAsync(requests+"/Bank/"+req));
            requestVersion=bankRequest.GetProperty("version").GetBytesFromBase64();
            await BankAction("Reserve",req,requestVersion,HttpStatusCode.BadRequest);
            var labUnitSnapshot=await Unit();
            var lab=new LabInput(unit,labUnitSnapshot.Unit.Version,req,requestVersion,"FIX","Confirmed","O+","Synthetic method","NonReactive","NonReactive","NonReactive","NonReactive","NonReactive","FIX-REPORT","Accepted","Synthetic fixture");
            Assert.NotEqual(Guid.Empty,(await Json(await client.PostAsJsonAsync(bankApi+"/Test",lab))).GetGuid());
            await Expect(await client.PostAsJsonAsync(bankApi+"/Test",lab),HttpStatusCode.BadRequest);
            await BankAction("Reserve",req,requestVersion);Assert.Equal("Reserved",(await Unit()).Unit.Status);
            Actor("hemo.bank.supervisor");
            var candidates=await Json(await client.PostAsJsonAsync(transferApi+"/Candidates",new DispatchCandidatesQuery(RequestGuid:req)));
            Assert.Empty(candidates.GetProperty("data").EnumerateArray());
            Actor("hemo.bloodbank");await BankAction("Ready");Assert.Equal("Ready",(await Unit()).Unit.Status);
            Actor("hemo.bank.supervisor");
            candidates=await Json(await client.PostAsJsonAsync(transferApi+"/Candidates",new DispatchCandidatesQuery(RequestGuid:req)));
            var candidate=Read<DispatchCandidate>(Assert.Single(candidates.GetProperty("data").EnumerateArray()));
            Assert.Equal(unit,candidate.UnitGuid);Assert.Equal(req,candidate.RequestGuid);
            var dispatch=new DispatchInput(candidate.UnitGuid,candidate.UnitVersion,candidate.UnitCode,candidate.WristbandCode,"Synthetic courier","FIX","FIX-BOX",0m,"Synthetic indicator",null,31,"Synthetic fixture");
            await Expect(await client.PostAsJsonAsync(transferApi+"/Dispatch",dispatch with{WristbandCode="FIX-WRONG"}),HttpStatusCode.BadRequest);
            var transfer=(await Json(await client.PostAsJsonAsync(transferApi+"/Dispatch",dispatch),HttpStatusCode.Created)).GetGuid();
            await Expect(await client.PostAsJsonAsync(transferApi+"/Dispatch",dispatch),HttpStatusCode.BadRequest);
            Assert.Equal("Issued",(await Unit()).Unit.Status);
            candidates=await Json(await client.PostAsJsonAsync(transferApi+"/Candidates",new DispatchCandidatesQuery(RequestGuid:req)));
            Assert.Empty(candidates.GetProperty("data").EnumerateArray());
            async Task<TransferDetail> Transfer()=>Read<TransferDetail>(await Json(await client.GetAsync(transferApi+"/Detail/"+transfer)));
            async Task TransferAction(string action,HttpStatusCode expected=HttpStatusCode.NoContent,Func<TransferActionInput,TransferActionInput>? edit=null)
            {
                var t=await Transfer();
                var payload=new TransferActionInput(transfer,t.Transfer.Version,t.Transfer.UnitCode,t.WristbandCode,31,"Synthetic fixture",0m,"Acceptable","Synthetic receiver","Synthetic equipment");
                await Expect(await client.PostAsJsonAsync(transferApi+"/"+action,edit==null?payload:edit(payload)),expected);
            }
            async Task Vital(string phase)
            {
                var t=await Transfer();
                var payload=new VitalInput(transfer,t.Transfer.Version,phase,DateTimeOffset.UtcNow,120,80,75,37m,98,16,null,"Synthetic observation",10m);
                Assert.NotEqual(Guid.Empty,(await Json(await client.PostAsJsonAsync(transferApi+"/Vital",payload))).GetGuid());
            }
            Actor("hemo.nurse");
            Assert.Equal("Dispatched",(await Transfer()).Transfer.Status);
            await TransferAction("Receive");
            await TransferAction("Verify",HttpStatusCode.BadRequest,x=>x with{WristbandCode="FIX-WRONG"});
            Assert.Equal("Received",(await Transfer()).Transfer.Status);
            await TransferAction("Verify");
            await TransferAction("Witness",HttpStatusCode.BadRequest);
            Assert.Equal("Verified",(await Transfer()).Transfer.Status);
            Actor("hemo.nurse.witness");await TransferAction("Witness");
            Actor("hemo.nurse");
            var witnessed=await Transfer();Assert.Equal("Witnessed",witnessed.Transfer.Status);
            Assert.Equal(actors["hemo.nurse"].User,witnessed.VerifiedBy);
            Assert.Equal(actors["hemo.nurse.witness"].User,witnessed.WitnessedBy);
            await TransferAction("Start",HttpStatusCode.BadRequest);
            await Vital("T0");await TransferAction("Start");
            await TransferAction("Complete",HttpStatusCode.BadRequest,x=>x with{VolumeMl=100m});
            Assert.Equal("InProgress",(await Transfer()).Transfer.Status);
            await Vital("T15");await Vital("End");await TransferAction("Complete",edit:x=>x with{VolumeMl=100m});
            var completed=await Transfer();
            Assert.Equal("Completed",completed.Transfer.Status);
            Assert.Equal(id,completed.Transfer.AdmissionGuid);
            Assert.Equal(req,completed.Transfer.RequestGuid);
            Assert.Equal(unit,completed.Transfer.UnitGuid);
            Assert.Equal(100m,completed.Transfer.VolumeMl);
            Assert.Equal(new[]{"T0","T15","End"},completed.Vitals.Select(x=>x.Phase));
            Assert.Equal(new[]{"Dispatch","Receive","Verify","Witness","Start","Complete"},completed.Events.Select(x=>x.Action).Where(x=>x!="Vital"));
            Actor("hemo.bank.supervisor");
            Assert.Equal("Transfused",(await Unit()).Unit.Status);

            // R03-03: reaction and quality acceptance using the same persisted transfer and seeded roles.
            const string hvApi="/Identity/Hemovigilance";
            Actor("hemo.nurse");
            var reactionInput=new ReactionInput(transfer,completed.Transfer.Version,Guid.NewGuid(),DateTimeOffset.UtcNow,new[]{"Unknown"},"Unknown","Synthetic observation","Synthetic record");
            await Expect(await client.PostAsJsonAsync(hvApi+"/Report",reactionInput with{OnsetAt=DateTimeOffset.UtcNow.AddDays(-1)}),HttpStatusCode.BadRequest);
            var reaction=(await Json(await client.PostAsJsonAsync(hvApi+"/Report",reactionInput),HttpStatusCode.Created)).GetGuid();
            Assert.Equal(reaction,(await Json(await client.PostAsJsonAsync(hvApi+"/Report",reactionInput),HttpStatusCode.Created)).GetGuid());
            async Task<HvDetail> Reaction()=>Read<HvDetail>(await Json(await client.GetAsync(hvApi+"/Detail/"+reaction)));
            async Task HvReview(string action,HttpStatusCode expected=HttpStatusCode.NoContent,Func<ReviewInput,ReviewInput>? edit=null)
            {
                var current=await Reaction();var payload=new ReviewInput(reaction,current.Case.Version,"Synthetic fixture");
                await Expect(await client.PostAsJsonAsync(hvApi+"/"+action,edit==null?payload:edit(payload)),expected);
            }
            var initialReaction=await Reaction();
            Assert.Equal(transfer,initialReaction.Case.TransferGuid);
            Assert.Equal("Completed",initialReaction.TransferStatus);
            Assert.Equal(actors["hemo.nurse"].User,initialReaction.ReporterUserGuid);
            await HvReview("Observe");
            await Expect(await client.PostAsJsonAsync(hvApi+"/Observe",new ReviewInput(reaction,initialReaction.Case.Version,"Stale observation")),HttpStatusCode.BadRequest);
            await HvReview("DoctorReview",HttpStatusCode.Forbidden);
            Actor("hemo.bloodbank");await HvReview("BankReview",HttpStatusCode.BadRequest);
            Actor("hemo.doctor");await HvReview("DoctorReview",edit:x=>x with{DiagnosisCode="Undetermined",Severity="Unknown",Imputability="Unknown",Outcome="Unknown",Actions="Synthetic action",DoctorReference="FIX"});
            Actor("hemo.bloodbank");await HvReview("BankReview",edit:x=>x with{SampleReference="FIX",ReportReference="FIX",Disposition="Synthetic disposition"});
            Actor("hemo.hv.officer");await HvReview("ReturnToDoctor");
            Assert.Null((await Reaction()).Case.DiagnosisCode);
            Actor("hemo.doctor");await HvReview("DoctorReview",edit:x=>x with{DiagnosisCode="Undetermined",Severity="Unknown",Imputability="Unknown",Outcome="Unknown",Actions="Synthetic action",DoctorReference="FIX"});
            Actor("hemo.bloodbank");await HvReview("BankReview",edit:x=>x with{SampleReference="FIX",ReportReference="FIX",Disposition="Synthetic disposition"});
            Actor("hemo.hv.officer");await HvReview("Investigate",edit:x=>x with{RcaRequired=true,ExternalStatus="Required"});
            ReviewInput Rca(ReviewInput x)=>x with{RcaLead="Fixture",RcaMethod="FiveWhys",MeetingAt=DateTimeOffset.UtcNow,Participants="Fixture",DirectCause="Fixture",RootCause="Fixture"};
            await HvReview("PublishRca",HttpStatusCode.BadRequest,Rca);
            var hvOwners=Read<List<HvOwner>>(await Json(await client.GetAsync(hvApi+"/Owners")));
            var nurseGuid=actors["hemo.nurse"].User;
            Assert.Contains(hvOwners,x=>x.UserGuid==nurseGuid);
            var capa=(await Json(await client.PostAsJsonAsync(hvApi+"/AssignCapa",new CapaCreateInput(reaction,(await Reaction()).Case.Version,"Fixture corrective action","Corrective",nurseGuid,DateTimeOffset.UtcNow.AddDays(1),"Fixture indicator")),HttpStatusCode.Created)).GetGuid();
            await HvReview("PublishRca",edit:Rca);
            Actor("hemo.hv.reviewer");await HvReview("Close",HttpStatusCode.BadRequest);
            async Task CapaAction(string action,int progress,HttpStatusCode expected=HttpStatusCode.NoContent)
            {
                var current=await Reaction();var line=current.Actions.Single(x=>x.Guid==capa);
                await Expect(await client.PostAsJsonAsync(hvApi+"/"+action,new CapaActionInput(capa,line.Version,current.Case.Version,progress,"Synthetic evidence")),expected);
            }
            Actor("hemo.doctor");await CapaAction("CapaProgress",100,HttpStatusCode.BadRequest);
            Actor("hemo.nurse");await CapaAction("CapaProgress",40);await CapaAction("CapaProgress",100);
            await CapaAction("CapaVerify",100,HttpStatusCode.Forbidden);
            Actor("hemo.hv.reviewer");await CapaAction("CapaReject",100);
            Actor("hemo.nurse");await CapaAction("CapaProgress",100);
            Actor("hemo.hv.reviewer");await CapaAction("CapaVerify",100);await HvReview("Close",HttpStatusCode.BadRequest);
            Actor("hemo.hv.officer");
            await HvReview("External",HttpStatusCode.BadRequest,x=>x with{ExternalStatus="SentManually"});
            await HvReview("External",edit:x=>x with{ExternalStatus="SentManually",ExternalReference="FIX-EXTERNAL"});
            var report=(await Json(await client.PostAsJsonAsync(hvApi+"/Archive",new ReportInput("Synthetic report",DateTimeOffset.UtcNow.AddDays(-1),DateTimeOffset.UtcNow,"Fixture")),HttpStatusCode.Created)).GetGuid();
            async Task<HvReportDetail> Archived()=>Read<HvReportDetail>(await Json(await client.GetAsync(hvApi+"/ReportDetail/"+report)));
            var archivedBefore=await Archived();
            Assert.Equal(1,archivedBefore.Summary.Total);Assert.Equal(0,archivedBefore.Summary.Closed);
            await Expect(await client.PostAsJsonAsync(hvApi+"/ReportExternal",new ReportExternalInput(report,archivedBefore.Report.Version,"SentManually","FIX-REPORT")),HttpStatusCode.NoContent);
            Actor("hemo.hv.reviewer");await HvReview("Close");
            var closedReaction=await Reaction();
            Assert.Equal("Closed",closedReaction.Case.Status);Assert.Equal("Verified",Assert.Single(closedReaction.Actions).Status);
            Assert.Contains(closedReaction.Events,x=>x.Action=="ReturnToDoctor");
            Assert.Equal(0,(await Archived()).Summary.Closed);
            var liveHv=Read<HvSummary>(await Json(await client.PostAsJsonAsync(hvApi+"/Stats",new HvFilters(Ward:"Fixture"))));
            Assert.Equal(1,liveHv.Closed);
            Actor("hemo.nurse");await HvReview("Observe",HttpStatusCode.BadRequest);
            Actor("hemo.admission");var finalAdmission=await Json(await client.GetAsync(admission+"/"+id));
            await Expect(await client.PostAsJsonAsync(admission+"/Review",new ReviewAdmissionCommand(id,"Clearance","Ready",31,"Synthetic documented review",finalAdmission.GetProperty("version").GetBytesFromBase64())),HttpStatusCode.NoContent);
            Assert.Equal("ReadyForDischarge",(await Json(await client.GetAsync(admission+"/"+id))).GetProperty("status").GetString());
            Actor("hemo.nurse");await Expect(await client.PostAsJsonAsync(requests+"/Nurse",requestInput with{ClientRequestId=Guid.NewGuid()}),HttpStatusCode.BadRequest);

            // Exercise the existing R02 quality fixtures, not fabricated statuses or direct handler calls.
            async Task<QualityDetail> Quality(string kind,Guid recordId)=>Read<QualityDetail>(await Json(await client.GetAsync(equipmentApi+"/"+kind+"Detail/"+recordId)));
            async Task<QualityRow> SingleQuality(string kind,QualityFilter? filter=null)
            {
                var page=await Json(await client.PostAsJsonAsync(equipmentApi+"/"+kind+"List",filter??new QualityFilter()));
                return Read<QualityRow>(Assert.Single(page.GetProperty("data").EnumerateArray()));
            }
            async Task QualityReview(string kind,Guid recordId,string action,HttpStatusCode expected=HttpStatusCode.NoContent)
            {
                var current=await Quality(kind,recordId);
                await Expect(await client.PostAsJsonAsync(equipmentApi+"/"+kind+action,new QualityAction(recordId,current.Record.Version,"Fixture review")),expected);
            }
            Actor("hemo.quality.officer");
            var auditRow=await SingleQuality("Audit");var auditDetail=await Quality("Audit",auditRow.Guid);
            Assert.Equal(1,auditDetail.AuditScore);Assert.Equal(2,auditDetail.AuditMaximum);
            Assert.NotEqual(Guid.Empty,(await Json(await client.PostAsJsonAsync(equipmentApi+"/AuditLine",new QualityLineInput(auditRow.Guid,auditDetail.Record.Version,"Fixture clause",new QualityLineData(Clause:"FIX-2",Score:2))))).GetGuid());
            await QualityReview("Audit",auditRow.Guid,"Submit");
            await QualityReview("Audit",auditRow.Guid,"Approve",HttpStatusCode.Forbidden);
            Actor("hemo.quality.reviewer");await QualityReview("Audit",auditRow.Guid,"Approve");
            auditDetail=await Quality("Audit",auditRow.Guid);Assert.Equal("Approved",auditDetail.Record.Status);Assert.Equal(3,auditDetail.AuditScore);Assert.Equal(4,auditDetail.AuditMaximum);
            var qcRow=await SingleQuality("Qc");await QualityReview("Qc",qcRow.Guid,"Reject");
            // A rejected QC is returned for correction; only the original seeded bank author can resubmit.
            Actor("hemo.quality.officer");await QualityReview("Qc",qcRow.Guid,"Submit",HttpStatusCode.BadRequest);
            Actor("hemo.bloodbank");await QualityReview("Qc",qcRow.Guid,"Submit");
            Actor("hemo.quality.reviewer");await QualityReview("Qc",qcRow.Guid,"Approve");
            Assert.Equal("Approved",(await Quality("Qc",qcRow.Guid)).Record.Status);
            Actor("hemo.quality.officer");
            var trainingRow=await SingleQuality("Training");await QualityReview("Training",trainingRow.Guid,"Submit",HttpStatusCode.BadRequest);
            var trainingDetail=await Quality("Training",trainingRow.Guid);var attendance=Assert.Single(trainingDetail.Lines);
            var trainingOwners=Read<List<QualityOwner>>(await Json(await client.GetAsync(equipmentApi+"/TrainingOwners")));
            Assert.Contains(trainingOwners,x=>x.UserGuid==attendance.OwnerUserGuid);
            await Json(await client.PostAsJsonAsync(equipmentApi+"/TrainingLine",new QualityLineInput(trainingRow.Guid,trainingDetail.Record.Version,attendance.Title,attendance.Data with{Attendance="Present",PreScore=10,PostScore=15,CertificateReference="FIX"},attendance.OwnerUserGuid,null,attendance.Guid,attendance.Version)));
            await QualityReview("Training",trainingRow.Guid,"Submit");
            Actor("hemo.quality.reviewer");await QualityReview("Training",trainingRow.Guid,"Approve");
            Assert.Equal("Approved",(await Quality("Training",trainingRow.Guid)).Record.Status);
            Actor("hemo.nurse");var meetingRow=await SingleQuality("Committee",new QualityFilter(Mine:true));
            async Task CommitteeAction(string action,int progress,HttpStatusCode expected=HttpStatusCode.NoContent)
            {
                var current=await Quality("Committee",meetingRow.Guid);var resolution=Assert.Single(current.Lines);
                await Expect(await client.PostAsJsonAsync(equipmentApi+"/Committee"+action,new ResolutionProgress(meetingRow.Guid,current.Record.Version,resolution.Guid,resolution.Version,progress,"Fixture evidence")),expected);
            }
            await CommitteeAction("Progress",100);await CommitteeAction("Verify",100,HttpStatusCode.Forbidden);
            Actor("hemo.quality.reviewer");await QualityReview("Committee",meetingRow.Guid,"Close",HttpStatusCode.BadRequest);
            await CommitteeAction("Return",100);
            Actor("hemo.nurse");await CommitteeAction("Progress",100);
            Actor("hemo.quality.reviewer");await CommitteeAction("Verify",100);await QualityReview("Committee",meetingRow.Guid,"Close");
            Assert.Equal("Closed",(await Quality("Committee",meetingRow.Guid)).Record.Status);
            var qualityStats=Read<QualityStats>(await Json(await client.PostAsJsonAsync(equipmentApi+"/Stats",new QualityStatsFilter())));
            Assert.Equal(1,qualityStats.Present);Assert.Equal(0,qualityStats.OpenResolutions);
            Actor("hemo.quality.officer");
            var facilityBefore=Read<FacilityView>(await Json(await client.GetAsync(equipmentApi+"/Facility")));
            var facilityUpdate=new FacilityInput(facilityBefore.Version,"Synthetic updated",null,null,null,null,null,null,"Fixture","Fixture change");
            await Expect(await client.PostAsJsonAsync(equipmentApi+"/FacilitySave",facilityUpdate),HttpStatusCode.NoContent);
            var facilityAfter=Read<FacilityView>(await Json(await client.GetAsync(equipmentApi+"/Facility")));
            Assert.Equal("Synthetic updated",facilityAfter.FacilityName);Assert.Contains(facilityAfter.History!,x=>x.Notes=="Fixture change");
            await Expect(await client.PostAsJsonAsync(equipmentApi+"/FacilitySave",facilityUpdate),HttpStatusCode.BadRequest);

            Actor("hemo.equipment.tech");e=await Equipment();
            var incident=(await Json(await client.PostAsJsonAsync(equipmentApi+"/IncidentReport",new IncidentInput(equipment,e.Equipment.Version,"Urgent","Synthetic incident")))).GetGuid();
            e=await Equipment();Assert.Equal("Hold",e.Equipment.Status);
            var incidentRow=e.Incidents.Single(x=>x.Guid==incident);
            Actor("hemo.equipment.reviewer");
            await Expect(await client.PostAsJsonAsync(equipmentApi+"/EquipmentRelease",new EquipmentActionInput(equipment,e.Equipment.Version,"Fixture premature review","FIX")),HttpStatusCode.BadRequest);
            Actor("hemo.equipment.tech");
            await Expect(await client.PostAsJsonAsync(equipmentApi+"/IncidentResolve",new IncidentResolve(incident,incidentRow.Version,e.Equipment.Version,"Synthetic resolution","FIX")),HttpStatusCode.NoContent);
            e=await Equipment();Assert.Equal("Resolved",e.Incidents.Single(x=>x.Guid==incident).Status);
            await Expect(await client.PostAsJsonAsync(equipmentApi+"/EquipmentService",new ServiceInput(equipment,e.Equipment.Version,"Calibration",DateTimeOffset.UtcNow,DateTimeOffset.UtcNow.AddDays(1),"FIX","Synthetic provider","Accepted","Synthetic checks","Synthetic only")),HttpStatusCode.NoContent);
            Actor("hemo.equipment.reviewer");e=await Equipment();
            await Expect(await client.PostAsJsonAsync(equipmentApi+"/EquipmentRelease",new EquipmentActionInput(equipment,e.Equipment.Version,"Fixture independent review","FIX")),HttpStatusCode.NoContent);
            Assert.Equal("Operational",(await Equipment()).Equipment.Status);
            Actor(manager);
            await Expect(await client.GetAsync(hvApi+"/Detail/"+reaction),HttpStatusCode.Forbidden);
            await Expect(await client.GetAsync(hvApi+"/ReportDetail/"+report),HttpStatusCode.Forbidden);
            await Expect(await client.GetAsync(equipmentApi+"/AuditDetail/"+auditRow.Guid),HttpStatusCode.Forbidden);
            Actor(manager);await Expect(await client.GetAsync(transferApi+"/Detail/"+transfer),HttpStatusCode.Forbidden);
            Actor(manager);await Expect(await client.GetAsync(admission+"/"+id),HttpStatusCode.Forbidden);
            await Expect(await client.GetAsync(requests+"/"+req),HttpStatusCode.Forbidden);
            // R05 runs after the complete existing clinical workflow, with real JWT, API endpoints and SQL.
            const string masterApi="/Identity/HemoMasterData",masterManager="hemo.admin";
            await Expect(await client.PostAsJsonAsync(masterApi+"/PhysicianList",new{}),HttpStatusCode.Forbidden);
            Actor(masterManager,unknownKey:true);
            await Expect(await client.GetAsync(masterApi+"/Capabilities"),HttpStatusCode.Unauthorized);
            Actor(masterManager);
            const string rolesApi="/Identity/Role",accessApi="/Identity/RoleAccess";
            Actor("hemo.admission");
            Assert.False((await Json(await client.PostAsJsonAsync(accessApi+"/CheckPagePermission",new{Menu=HemoAdminIamSeed.Roles}))).GetBoolean());
            await Expect(await client.GetAsync(rolesApi+"/RoleFindAllTree"),HttpStatusCode.Forbidden);
            Actor(masterManager,unknownKey:true);
            await Expect(await client.GetAsync(rolesApi+"/RoleFindAllTree"),HttpStatusCode.Unauthorized);
            Actor(masterManager);
            Assert.True((await Json(await client.PostAsJsonAsync(accessApi+"/CheckPagePermission",new{Menu=HemoAdminIamSeed.Roles}))).GetBoolean());
            var tree=await Json(await client.GetAsync(rolesApi+"/RoleFindAllTree"));
            Assert.Contains(tree.EnumerateArray(),x=>x.GetProperty("label").GetString()!.Contains("پذیرش"));
            Assert.DoesNotContain(tree.EnumerateArray(),x=>x.GetProperty("label").GetString()=="Admin");
            Guid clinicalMenu,clinicalApi,iamMenu,iamApi,rootRole;
            using(var scope=app.Services.CreateScope())
            {
                var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                var entry=await db.MenuApi.Include(x=>x.Menu).Include(x=>x.Api).FirstAsync(x=>x.Menu.routerLink=="/admission"&&x.Api.DownstreamPathTemplate=="/Identity/PatientAdmission/Stats");
                clinicalMenu=entry.MenuGUID;clinicalApi=entry.ApiGUID;
                var iam=await db.MenuApi.Include(x=>x.Menu).FirstAsync(x=>x.Menu.routerLink==HemoAdminIamSeed.Roles);
                iamMenu=iam.MenuGUID;iamApi=iam.ApiGUID;
                rootRole=await db.Role.Where(x=>x.Gkey==1).Select(x=>x.GUID).SingleAsync();
            }
            await Expect(await client.GetAsync(rolesApi+"/"+rootRole),HttpStatusCode.Forbidden);
            var newRole=(await Json(await client.PostAsJsonAsync(rolesApi,new{name="Synthetic IAM role"}),HttpStatusCode.Created)).GetGuid();
            Assert.Equal("Synthetic IAM role",(await Json(await client.GetAsync(rolesApi+"/"+newRole))).GetProperty("name").GetString());
            await Expect(await client.PutAsJsonAsync(rolesApi,new{guid=newRole,name="Synthetic IAM renamed"}),HttpStatusCode.NoContent);
            var choices=await Json(await client.GetAsync("/Identity/MenuApi/BindByMenu/"+clinicalMenu));
            Assert.Contains(choices.EnumerateArray(),x=>x.GetProperty("apiGUID").GetGuid()==clinicalApi);
            Assert.Empty((await Json(await client.GetAsync("/Identity/MenuApi/BindByMenu/"+iamMenu))).EnumerateArray());
            await Expect(await client.PostAsJsonAsync(accessApi,new{roleGUID=newRole,menuGUID=iamMenu,apiGUID=new[]{iamApi}}),HttpStatusCode.Forbidden);
            await Expect(await client.PostAsJsonAsync(accessApi,new{roleGUID=newRole,menuGUID=clinicalMenu,apiGUID=new Guid?[]{null}}),HttpStatusCode.Forbidden);
            await Expect(await client.PostAsJsonAsync(accessApi,new{roleGUID=newRole,menuGUID=clinicalMenu,apiGUID=new[]{clinicalApi}}),HttpStatusCode.Created);
            Guid newGrant;
            using(var scope=app.Services.CreateScope())
            {
                var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                newGrant=await db.RoleAccess.Where(x=>x.RoleGUID==newRole&&x.MenuGUID==clinicalMenu&&x.ApiGUID==clinicalApi).Select(x=>x.GUID).SingleAsync();
            }
            await Expect(await client.PostAsJsonAsync(admission+"/Stats",new{}),HttpStatusCode.Forbidden);

            // Real template staff provisioning, with all external services disabled.
            const string usersApi="/Identity/User",assignApi="/Identity/UserRole";
            var staffPassword="T!"+Guid.NewGuid().ToString("N");
            var staffInput=new{username="r06.synthetic.staff",password=staffPassword,firstName="Synthetic",lastName="Staff",mobile="09120000000",nationalcode="0000000000"};
            Actor("hemo.viewer");
            await Expect(await client.PostAsJsonAsync(usersApi,staffInput),HttpStatusCode.Forbidden);
            await Expect(await client.PostAsJsonAsync(usersApi+"/BindPaging",new{}),HttpStatusCode.Forbidden);
            Actor(masterManager);
            Assert.True((await Json(await client.PostAsJsonAsync(accessApi+"/CheckPagePermission",new{Menu=HemoAdminIamSeed.Users}))).GetBoolean());
            var staff=(await Json(await client.PostAsJsonAsync(usersApi,staffInput),HttpStatusCode.Created)).GetGuid();
            await Expect(await client.PostAsJsonAsync(usersApi,staffInput),HttpStatusCode.BadRequest);
            Guid facility,adminRole,rootOrg;
            using(var scope=app.Services.CreateScope())
            {
                var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                var u=await db.User.SingleAsync(x=>x.GUID==staff);
                Assert.Equal(UserService.HashPassword(staff,staffPassword),u.Password);
                Assert.True(u.ForceChangePassword);Assert.False(u.MobileIsConfirm);
                Assert.False(await db.UserRole.AnyAsync(r=>r.UserGUID==staff));
                Assert.False(await db.OrgLocation.AnyAsync(o=>o.UserGUID==staff));
                var current=await db.UserRole.SingleAsync(r=>r.UserGUID==actors[masterManager].User);
                facility=current.OrgLocationGUID;adminRole=current.RoleGUID;
                // The demo facility can itself be Gkey=1. Use a distinct synthetic organization.
                var foreignOrg=new OrgLocation{Name="Synthetic external facility R06"};
                db.OrgLocation.Add(foreignOrg);await db.SaveChangesAsync();
                rootOrg=foreignOrg.GUID;
                Assert.Empty(await Application.Core.User_core.Commands.UserLogin.HemoLoginContext.EligibleRoles(db,staff,DateTime.Now).ToListAsync());
            }
            var userList=await Json(await client.PostAsJsonAsync(usersApi+"/BindPaging",new{pageNumber=1,pageSize=100,filters=Array.Empty<object>()}));
            Assert.Contains(userList.GetProperty("data").EnumerateArray(),u=>u.GetProperty("guid").GetGuid()==staff);
            Assert.DoesNotContain(userList.GetProperty("data").EnumerateArray(),u=>u.GetProperty("guid").GetGuid()==actors[masterManager].User);
            Assert.Equal("r06.synthetic.staff",(await Json(await client.GetAsync(usersApi+"/"+staff))).GetProperty("username").GetString());
            await Expect(await client.GetAsync(usersApi+"/"+actors[masterManager].User),HttpStatusCode.Forbidden);
            await Expect(await client.PutAsJsonAsync(usersApi,new{guid=staff,username=staffInput.username,firstName="Synthetic",lastName="Edited staff",password2="*********",mobile=staffInput.mobile,nationalcode=staffInput.nationalcode}),HttpStatusCode.NoContent);
            await Expect(await client.PutAsJsonAsync(usersApi+"/UserBlockUser",new{guid=staff,blocked=true}),HttpStatusCode.NoContent);
            await Expect(await client.PutAsJsonAsync(usersApi+"/UserBlockUser",new{guid=staff,blocked=false}),HttpStatusCode.NoContent);
            await Expect(await client.PutAsJsonAsync(usersApi+"/UserLockUser",new{guid=staff,locked=true}),HttpStatusCode.NoContent);
            await Expect(await client.PutAsJsonAsync(usersApi+"/UserLockUser",new{guid=staff,locked=false}),HttpStatusCode.NoContent);
            var orgChoices=await Json(await client.PostAsJsonAsync("/Identity/OrgLocation/SimpleBindPaging",new{pageNumber=1,pageSize=20,filters=Array.Empty<object>()}));
            Assert.Equal(facility,Assert.Single(orgChoices.GetProperty("data").EnumerateArray()).GetProperty("guid").GetGuid());
            var expiration=DateTime.Now.AddYears(1);
            await Expect(await client.PostAsJsonAsync(assignApi,new{userGUID=staff,roleGUID=rootRole,orgLocationGUID=facility,expireDate=expiration}),HttpStatusCode.Forbidden);
            await Expect(await client.PostAsJsonAsync(assignApi,new{userGUID=staff,roleGUID=adminRole,orgLocationGUID=facility,expireDate=expiration}),HttpStatusCode.Forbidden);
            await Expect(await client.PostAsJsonAsync(assignApi,new{userGUID=staff,roleGUID=newRole,orgLocationGUID=rootOrg,expireDate=expiration}),HttpStatusCode.Forbidden);
            await Expect(await client.PostAsJsonAsync(assignApi,new{userGUID=actors[masterManager].User,roleGUID=newRole,orgLocationGUID=facility,expireDate=expiration}),HttpStatusCode.Forbidden);
            var assignmentId=(await Json(await client.PostAsJsonAsync(assignApi,new{userGUID=staff,roleGUID=newRole,orgLocationGUID=facility,expireDate=expiration}),HttpStatusCode.Created)).GetGuid();
            await Expect(await client.PostAsJsonAsync(assignApi,new{userGUID=staff,roleGUID=newRole,orgLocationGUID=facility,expireDate=expiration}),HttpStatusCode.BadRequest);
            var assignmentPage=await Json(await client.PostAsJsonAsync(assignApi+"/BindPaging",new{userID=staff,pageNumber=1,pageSize=20,filters=Array.Empty<object>()}));
            Assert.Equal(assignmentId,Assert.Single(assignmentPage.GetProperty("data").EnumerateArray()).GetProperty("guid").GetGuid());
            Assert.Equal(newRole,(await Json(await client.GetAsync(assignApi+"/"+assignmentId))).GetProperty("roleGUID").GetGuid());
            await Expect(await client.PutAsJsonAsync(assignApi,new{guid=assignmentId,userGUID=staff,roleGUID=adminRole,orgLocationGUID=facility,expireDate=expiration}),HttpStatusCode.Forbidden);
            await Expect(await client.PutAsJsonAsync(assignApi,new{guid=assignmentId,userGUID=staff,roleGUID=newRole,orgLocationGUID=facility,expireDate=expiration.AddDays(1)}),HttpStatusCode.NoContent);
            await Expect(await client.DeleteAsync(usersApi+"/"+staff),HttpStatusCode.Forbidden);
            await Expect(await client.DeleteAsync(assignApi+"/"+assignmentId),HttpStatusCode.NoContent);
            await Expect(await client.DeleteAsync(usersApi+"/"+staff),HttpStatusCode.Forbidden);
            using(var scope=app.Services.CreateScope())
            {
                var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                var u=await db.User.SingleAsync(x=>x.GUID==staff);
                Assert.Equal(Application.Core.MasterData_core.HemoAdminPolicy.AssignedUserMarker(facility),u.ConvertID);
                Assert.Empty(await Application.Core.User_core.Commands.UserLogin.HemoLoginContext.EligibleRoles(db,staff,DateTime.Now).ToListAsync());
            }
            var unassignedList=await Json(await client.PostAsJsonAsync(usersApi+"/BindPaging",new{pageNumber=1,pageSize=100,filters=Array.Empty<object>()}));
            Assert.Contains(unassignedList.GetProperty("data").EnumerateArray(),u=>u.GetProperty("guid").GetGuid()==staff);
            var reassignment=(await Json(await client.PostAsJsonAsync(assignApi,new{userGUID=staff,roleGUID=newRole,orgLocationGUID=facility,expireDate=expiration}),HttpStatusCode.Created)).GetGuid();
            await Expect(await client.DeleteAsync(assignApi+"/"+reassignment),HttpStatusCode.NoContent);
            await Expect(await client.DeleteAsync(usersApi+"/"+staff),HttpStatusCode.Forbidden);
            var pending=(await Json(await client.PostAsJsonAsync(usersApi,new{username="r06.synthetic.pending",password=staffPassword,firstName="Synthetic",lastName="Pending"}),HttpStatusCode.Created)).GetGuid();
            await Expect(await client.DeleteAsync(usersApi+"/"+pending),HttpStatusCode.NoContent);
            await Expect(await client.DeleteAsync(accessApi+"/"+newGrant),HttpStatusCode.NoContent);
            await Expect(await client.DeleteAsync(rolesApi+"/"+newRole),HttpStatusCode.NoContent);

            // Scoped list requests must not expose non-projected entity properties.
            await Expect(await client.PostAsJsonAsync(usersApi+"/BindPaging",new{sortBy="Sensitive"}),HttpStatusCode.Forbidden);
            await Expect(await client.PostAsJsonAsync(rolesApi+"/BindPaging",new{sortBy="Sensitive"}),HttpStatusCode.Forbidden);
            await Expect(await client.PostAsJsonAsync(assignApi+"/BindPaging",new{userID=staff,sortBy="Sensitive"}),HttpStatusCode.Forbidden);
            // Invitations: scope, explicit grants and recipient consent are independent of role assignment.
            const string inviteApi="/Identity/UserInvite";
            Actor("hemo.viewer");
            Assert.False((await Json(await client.PostAsJsonAsync(accessApi+"/CheckPagePermission",new{Menu=HemoAdminIamSeed.Invites}))).GetBoolean());
            await Expect(await client.PostAsJsonAsync(inviteApi+"/BindPaging",new{}),HttpStatusCode.Forbidden);
            await Expect(await client.PostAsJsonAsync(inviteApi,new{userInfo=staffInput.username}),HttpStatusCode.Forbidden);
            Actor(masterManager);
            Assert.True((await Json(await client.PostAsJsonAsync(accessApi+"/CheckPagePermission",new{Menu=HemoAdminIamSeed.Invites}))).GetBoolean());
            await Expect(await client.PostAsJsonAsync(inviteApi,new{userInfo=masterManager}),HttpStatusCode.BadRequest);
            var localInvite=(await Json(await client.PostAsJsonAsync(inviteApi,new{userInfo=staffInput.username}),HttpStatusCode.Created)).GetGuid();
            await Expect(await client.PostAsJsonAsync(inviteApi,new{userInfo=staffInput.username}),HttpStatusCode.BadRequest);
            Guid foreignInvite;
            using(var scope=app.Services.CreateScope())
            {
                var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                var foreign=new UserInvite{UserGUID=staff,OrgLocationGUID=rootOrg,UserInfo=staffInput.username,OrgLocationAccepted=true};
                db.UserInvite.Add(foreign);await db.SaveChangesAsync();foreignInvite=foreign.GUID;
                Assert.False(await db.UserRole.AnyAsync(r=>r.UserGUID==staff));
                Assert.Null((await db.UserInvite.SingleAsync(i=>i.GUID==localInvite)).UserAccepted);
            }
            var invites=await Json(await client.PostAsJsonAsync(inviteApi+"/BindPaging",new{pageNumber=1,pageSize=100,filters=Array.Empty<object>()}));
            Assert.Contains(invites.GetProperty("data").EnumerateArray(),r=>r.GetProperty("guid").GetGuid()==localInvite);
            Assert.DoesNotContain(invites.GetProperty("data").EnumerateArray(),r=>r.GetProperty("guid").GetGuid()==foreignInvite);
            await Expect(await client.DeleteAsync(inviteApi+"/"+foreignInvite),HttpStatusCode.Forbidden);
            await Expect(await client.PutAsJsonAsync(inviteApi,new{guid=localInvite,userGUID=staff,orgLocationGUID=facility,userAccepted=true,userInfo=staffInput.username}),HttpStatusCode.Forbidden);
            await Expect(await client.PutAsJsonAsync(inviteApi+"/UpdateStatusUserInvite",new{guid=localInvite,userAccepted=true}),HttpStatusCode.Forbidden);
            await Expect(await client.PutAsJsonAsync(accessApi+"/UpdateAccessFromOrglocation",new{roleGUID=rootRole,menuGUIDs=Array.Empty<Guid>(),orglocationPackageGUID=Guid.NewGuid()}),HttpStatusCode.Forbidden);
            await Expect(await client.DeleteAsync(inviteApi+"/"+localInvite),HttpStatusCode.NoContent);
            var acceptedInvite=(await Json(await client.PostAsJsonAsync(inviteApi,new{userInfo=staffInput.username}),HttpStatusCode.Created)).GetGuid();
            using(var scope=app.Services.CreateScope())
            {
                var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                var accepted=await db.UserInvite.SingleAsync(i=>i.GUID==acceptedInvite);accepted.UserAccepted=true;await db.SaveChangesAsync();
            }
            await Expect(await client.DeleteAsync(inviteApi+"/"+acceptedInvite),HttpStatusCode.Forbidden);

            // The recipient can respond to their own approved invitation without a management grant.
            Guid viewerInvite,unapprovedInvite;
            using(var scope=app.Services.CreateScope())
            {
                var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                var own=new UserInvite{UserGUID=actors["hemo.viewer"].User,OrgLocationGUID=facility,UserInfo="hemo.viewer",OrgLocationAccepted=true};
                var unapproved=new UserInvite{UserGUID=actors["hemo.viewer"].User,OrgLocationGUID=rootOrg,UserInfo="hemo.viewer",OrgLocationAccepted=false};
                db.UserInvite.AddRange(own,unapproved);await db.SaveChangesAsync();
                viewerInvite=own.GUID;unapprovedInvite=unapproved.GUID;
            }
            Actor("hemo.viewer",unknownKey:true);
            await Expect(await client.PostAsJsonAsync(inviteApi+"/BindCurrentUserInvites",new{}),HttpStatusCode.Unauthorized);
            Actor("hemo.viewer");
            var inbox=await Json(await client.PostAsJsonAsync(inviteApi+"/BindCurrentUserInvites",new{}));
            Assert.Contains(inbox.GetProperty("data").EnumerateArray(),r=>r.GetProperty("guid").GetGuid()==viewerInvite);
            Assert.DoesNotContain(inbox.GetProperty("data").EnumerateArray(),r=>r.GetProperty("guid").GetGuid()==unapprovedInvite);
            await Expect(await client.PutAsJsonAsync(inviteApi+"/UpdateStatusUserInvite",new{guid=unapprovedInvite,userAccepted=true}),HttpStatusCode.Forbidden);
            await Expect(await client.PutAsJsonAsync(inviteApi+"/UpdateStatusUserInvite",new{guid=viewerInvite,userAccepted=true}),HttpStatusCode.NoContent);
            Actor(masterManager);

            // Shared metadata is inspectable only within HEMO, never editable by a scoped Admin.
            Guid outsideMenu,outsideApi,outsideLink,outsideSubsystem,outsideType,centerType;
            using(var scope=app.Services.CreateScope())
            {
                var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                var m=new Menu{label="Unrelated fixture R06",routerLink="/unrelated-r06",ShowInMenu=true,IsPublic=false};
                var s=new SubSystem{Name="Unrelated subsystem R06",Host="127.0.0.1",Port=18003,Active=true};
                db.Menu.Add(m);db.SubSystem.Add(s);await db.SaveChangesAsync();
                var a=new Api{SubSystemGUID=s.GUID,APITypeName="get",DownstreamPathTemplate="/Identity/UnrelatedR06",UpstreamPathTemplate="/Identity/UnrelatedR06",Title="Unrelated API R06",Active=true,IsPublic=false};
                db.Api.Add(a);await db.SaveChangesAsync();
                var link=new MenuApi{MenuGUID=m.GUID,ApiGUID=a.GUID};
                db.MenuApi.Add(link);
                var t=new OrgLocationType{Name="External type R06"};var local=new OrgLocationType{Name="HEMO center type R06"};
                db.OrgLocationType.AddRange(t,local);await db.SaveChangesAsync();
                var center=await db.OrgLocation.SingleAsync(o=>o.GUID==facility);
                center.OrgLocationTypeGUIO=local.GUID;await db.SaveChangesAsync();
                outsideMenu=m.GUID;outsideApi=a.GUID;outsideLink=link.GUID;outsideSubsystem=s.GUID;outsideType=t.GUID;centerType=local.GUID;
            }
            var metadataPages=new (string Page,string Api,string Shape,Guid? Exclude)[]{
                (HemoAdminIamSeed.Menus,"Menu","tree",outsideMenu),
                (HemoAdminIamSeed.Apis,"Api","flat",outsideApi),
                (HemoAdminIamSeed.MenuApis,"MenuApi","flat",outsideLink),
                (HemoAdminIamSeed.Subsystems,"SubSystem","flat",outsideSubsystem),
                (HemoAdminIamSeed.Organizations,"OrgLocation","tree",rootOrg),
                (HemoAdminIamSeed.OrganizationTypes,"OrgLocationType","flat",outsideType)
            };
            var paging=new{pageNumber=1,pageSize=1000,filters=Array.Empty<object>()};
            foreach(var entry in metadataPages)
            {
                Actor("hemo.viewer");
                Assert.False((await Json(await client.PostAsJsonAsync(accessApi+"/CheckPagePermission",new{Menu=entry.Page}))).GetBoolean());
                await Expect(await client.PostAsJsonAsync("/Identity/"+entry.Api+"/BindPaging",paging),HttpStatusCode.Forbidden);
                Actor(masterManager);
                Assert.True((await Json(await client.PostAsJsonAsync(accessApi+"/CheckPagePermission",new{Menu=entry.Page}))).GetBoolean());
                var page=await Json(await client.PostAsJsonAsync("/Identity/"+entry.Api+"/BindPaging",paging));
                var rows=page.GetProperty("data").EnumerateArray().Select(x=>entry.Shape=="tree"?x.GetProperty("data"):x).ToList();
                Assert.NotEmpty(rows);
                Assert.DoesNotContain(rows,x=>x.GetProperty("guid").GetGuid()==entry.Exclude);
                if(entry.Api=="OrgLocation")Assert.Equal(facility,Assert.Single(rows).GetProperty("guid").GetGuid());
                if(entry.Api=="OrgLocationType")Assert.Equal(centerType,Assert.Single(rows).GetProperty("guid").GetGuid());
            }
            // Scope also applies to direct child requests and property-path filters.
            Assert.Empty((await Json(await client.PostAsJsonAsync("/Identity/Menu/BindPaging",new{pGUID=outsideMenu}))).GetProperty("data").EnumerateArray());
            await Expect(await client.PostAsJsonAsync("/Identity/Api/BindPaging",new{sortBy="Sensitive"}),HttpStatusCode.Forbidden);
            await Expect(await client.PostAsJsonAsync("/Identity/Api/BindPaging",new{filters=new[]{new{filterBy="Sensitive",value="x",operatorType="contains"}}}),HttpStatusCode.Forbidden);
            foreach(var metadataTarget in new[]{("Menu",outsideMenu),("Api",outsideApi),("MenuApi",outsideLink),("SubSystem",outsideSubsystem),("OrgLocationType",outsideType)})
                await Expect(await client.DeleteAsync("/Identity/"+metadataTarget.Item1+"/"+metadataTarget.Item2),HttpStatusCode.Forbidden);
            await Expect(await client.PutAsJsonAsync("/Identity/Menu/UpdateMenuIsPublic",new{guid=outsideMenu}),HttpStatusCode.Forbidden);
            await Expect(await client.PutAsJsonAsync("/Identity/SubSystem/UpdateSubSystemIsActive",new{guid=outsideSubsystem,active=false}),HttpStatusCode.Forbidden);
            await Expect(await client.PostAsJsonAsync("/Identity/Api/UpateApiList",new{}),HttpStatusCode.Forbidden);
            await Expect(await client.GetAsync("/Identity/OrgLocation/"+rootOrg),HttpStatusCode.Forbidden);
            await Expect(await client.PutAsJsonAsync("/Identity/OrgLocation",new{guid=rootOrg,name="Forbidden"}),HttpStatusCode.Forbidden);
            await Expect(await client.PostAsJsonAsync("/Identity/OrgLocation",new{name="Forbidden"}),HttpStatusCode.Forbidden);
            await Expect(await client.DeleteAsync("/Identity/OrgLocation/"+facility),HttpStatusCode.Forbidden);
            var currentCenter=await Json(await client.GetAsync("/Identity/OrgLocation/"+facility));
            var centerName=currentCenter.GetProperty("name").GetString();
            await Expect(await client.PutAsJsonAsync("/Identity/OrgLocation",new{guid=facility,name=centerName,address="Synthetic R06 center address"}),HttpStatusCode.NoContent);
            Assert.Equal("Synthetic R06 center address",(await Json(await client.GetAsync("/Identity/OrgLocation/"+facility))).GetProperty("address").GetString());
            var selectedRoles=await Json(await client.GetAsync(assignApi+"/GetCurrentUserRoles"));
            Assert.Contains(selectedRoles.EnumerateArray(),r=>r.GetProperty("gkey").GetInt64()==actors[masterManager].Role&&r.GetProperty("scopedHemoAdmin").GetBoolean());
            var masterCaps=await Json(await client.GetAsync(masterApi+"/Capabilities"));
            Assert.True(masterCaps.GetProperty("physicianList").GetBoolean());
            Assert.True(masterCaps.GetProperty("physicianEdit").GetBoolean());
            Assert.True((await Json(await client.PostAsJsonAsync("/Identity/RoleAccess/CheckPagePermission",new{Menu="/hemo/master-data/physicians"}))).GetBoolean());
            await Expect(await client.PostAsJsonAsync(admission+"/BindPaging",new{}),HttpStatusCode.Forbidden);
            var doctors=await Json(await client.PostAsJsonAsync(masterApi+"/PhysicianList",new{search="DEMO-R05-DOCTOR",pageNumber=1,pageSize=20}));
            var physician=Assert.Single(doctors.GetProperty("data").EnumerateArray());
            Assert.True(physician.GetProperty("active").GetBoolean());Assert.True(physician.GetProperty("selectable").GetBoolean());
            var physicianId=physician.GetProperty("guid").GetGuid();var doctorUser=physician.GetProperty("userGuid").GetGuid();
            Assert.Equal(actors["hemo.doctor"].User,doctorUser);
            var editProfile=new{guid=physicianId,medicalCouncilNumber="DEMO-R05-DOCTOR",specialty="Synthetic HTTP",active=false,version=physician.GetProperty("version").GetString()};
            await Expect(await client.PostAsJsonAsync(masterApi+"/PhysicianEdit",editProfile),HttpStatusCode.NoContent);
            await Expect(await client.PostAsJsonAsync(masterApi+"/PhysicianEdit",editProfile),HttpStatusCode.BadRequest);
            Actor("hemo.admission");
            Assert.True((await Json(await client.GetAsync(admission+"/Capabilities"))).GetProperty("physicianLookup").GetBoolean());
            await Expect(await client.PostAsJsonAsync(masterApi+"/PhysicianList",new{}),HttpStatusCode.Forbidden);
            Assert.Empty((await Json(await client.PostAsJsonAsync(masterApi+"/PhysicianLookup",new{}))).GetProperty("data").EnumerateArray());
            await Expect(await client.PostAsJsonAsync(admission,input with{HisNumber="FIX-HTTP-R05-INACTIVE",PhysicianUserGuid=doctorUser}),HttpStatusCode.BadRequest);
            Actor(masterManager);
            var inactiveProfile=Assert.Single((await Json(await client.PostAsJsonAsync(masterApi+"/PhysicianList",new{active=false}))).GetProperty("data").EnumerateArray());
            await Expect(await client.PostAsJsonAsync(masterApi+"/PhysicianEdit",new{guid=physicianId,medicalCouncilNumber="DEMO-R05-DOCTOR",specialty="Synthetic HTTP",active=true,version=inactiveProfile.GetProperty("version").GetString()}),HttpStatusCode.NoContent);
            Actor("hemo.admission");
            var selectedDoctor=Assert.Single((await Json(await client.PostAsJsonAsync(masterApi+"/PhysicianLookup",new{search="DEMO-R05-DOCTOR"}))).GetProperty("data").EnumerateArray());
            var linkedAdmission=(await Json(await client.PostAsJsonAsync(admission,input with{HisNumber="FIX-HTTP-R05-LINKED",Physician="untrusted label",PhysicianUserGuid=doctorUser}),HttpStatusCode.Created)).GetGuid();
            var linkedDetail=await Json(await client.GetAsync(admission+"/"+linkedAdmission));
            Assert.Equal(doctorUser,linkedDetail.GetProperty("physicianUserGuid").GetGuid());
            Assert.Equal(selectedDoctor.GetProperty("name").GetString(),linkedDetail.GetProperty("physician").GetString());
            Assert.Equal(JsonValueKind.Null,(await Json(await client.GetAsync(admission+"/"+id))).GetProperty("physicianUserGuid").ValueKind);
            // Physician directory may use a valid user assignment without a supplementary profile.
            Guid physicianAssignment;
            using(var scope=app.Services.CreateScope())
            {
                var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                var u=await db.User.SingleAsync(x=>x.GUID==staff);
                u.ForceChangePassword=false;
                var physicianRole=await db.UserRole.SingleAsync(x=>x.UserGUID==doctorUser&&x.OrgLocationGUID==facility);
                var assignment=new UserRole{UserGUID=staff,RoleGUID=physicianRole.RoleGUID,OrgLocationGUID=facility,ExpireDate=DateTime.Now.AddYears(1)};
                db.UserRole.Add(assignment);await db.SaveChangesAsync();
                physicianAssignment=assignment.GUID;
                Assert.False(await db.HemoPhysicianProfile.AnyAsync(p=>p.UserGUID==staff));
            }
            var withoutProfile=Assert.Single((await Json(await client.PostAsJsonAsync(masterApi+"/PhysicianLookup",new{search="Edited staff"}))).GetProperty("data").EnumerateArray());
            Assert.Equal(staff,withoutProfile.GetProperty("userGuid").GetGuid());
            Assert.Equal(JsonValueKind.Null,withoutProfile.GetProperty("medicalCouncilNumber").ValueKind);
            await Expect(await client.PostAsJsonAsync(admission,input with{HisNumber="FIX-R07-NOT-DOCTOR",PhysicianUserGuid=actors["hemo.nurse"].User}),HttpStatusCode.BadRequest);
            var unprofiledAdmission=(await Json(await client.PostAsJsonAsync(admission,input with{HisNumber="FIX-R07-DOCTOR-USER",PhysicianUserGuid=staff,Physician="untrusted label"}),HttpStatusCode.Created)).GetGuid();
            var unprofiledDetail=await Json(await client.GetAsync(admission+"/"+unprofiledAdmission));
            Assert.Equal(staff,unprofiledDetail.GetProperty("physicianUserGuid").GetGuid());
            Assert.Equal(withoutProfile.GetProperty("name").GetString(),unprofiledDetail.GetProperty("physician").GetString());
            using(var scope=app.Services.CreateScope())
            {
                var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                var assignment=await db.UserRole.SingleAsync(x=>x.GUID==physicianAssignment);
                assignment.ExpireDate=DateTime.Now.AddDays(-1);
                await db.SaveChangesAsync();
            }
            Assert.Empty((await Json(await client.PostAsJsonAsync(masterApi+"/PhysicianLookup",new{search="Edited staff"}))).GetProperty("data").EnumerateArray());
            await Expect(await client.PostAsJsonAsync(admission,input with{HisNumber="FIX-R07-EXPIRED-DOCTOR",PhysicianUserGuid=staff}),HttpStatusCode.BadRequest);
            // Exercise the organization boundary separately from expiration and account flags.
            using(var scope=app.Services.CreateScope())
            {
                var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                var assignment=await db.UserRole.SingleAsync(x=>x.GUID==physicianAssignment);
                assignment.ExpireDate=DateTime.Now.AddYears(1);
                assignment.OrgLocationGUID=rootOrg;
                await db.SaveChangesAsync();
            }
            Assert.Empty((await Json(await client.PostAsJsonAsync(masterApi+"/PhysicianLookup",new{search="Edited staff"}))).GetProperty("data").EnumerateArray());
            await Expect(await client.PostAsJsonAsync(admission,input with{HisNumber="FIX-R07-FOREIGN-DOCTOR",PhysicianUserGuid=staff}),HttpStatusCode.BadRequest);
            using(var scope=app.Services.CreateScope())
            {
                var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                var assignment=await db.UserRole.SingleAsync(x=>x.GUID==physicianAssignment);
                assignment.OrgLocationGUID=facility;assignment.ExpireDate=DateTime.Now.AddDays(-1);
                var u=await db.User.SingleAsync(x=>x.GUID==staff);u.ForceChangePassword=true;
                await db.SaveChangesAsync();
            }
            Assert.Equal(staff,(await Json(await client.GetAsync(admission+"/"+unprofiledAdmission))).GetProperty("physicianUserGuid").GetGuid());
            Actor("hemo.viewer");
            await Expect(await client.PostAsJsonAsync(masterApi+"/PhysicianLookup",new{}),HttpStatusCode.Forbidden);
            Assert.False((await Json(await client.PostAsJsonAsync("/Identity/RoleAccess/CheckPagePermission",new{Menu="/hemo/master-data/physicians"}))).GetBoolean());
            // R05 care catalog: real HTTP role boundaries and persisted snapshots.
            await Expect(await client.PostAsJsonAsync(masterApi+"/CareBedLookup",new{}),HttpStatusCode.Forbidden);
            Actor(masterManager);
            Assert.True((await Json(await client.PostAsJsonAsync("/Identity/RoleAccess/CheckPagePermission",new{Menu=HemoMasterDataDemoSeed.CarePath}))).GetBoolean());
            var wardPage=await Json(await client.PostAsJsonAsync(masterApi+"/CareLocationList",new{kind="Ward"}));
            var wardId=Assert.Single(wardPage.GetProperty("data").EnumerateArray()).GetProperty("guid").GetGuid();
            var hospitalRow=Assert.Single((await Json(await client.PostAsJsonAsync(masterApi+"/CareLocationList",new{kind="Facility"}))).GetProperty("data").EnumerateArray());
            Assert.Equal(facility,hospitalRow.GetProperty("guid").GetGuid());
            Assert.True(int.TryParse(hospitalRow.GetProperty("code").GetString(),out var hospitalCode)&&hospitalCode>0);
            await Expect(await client.PostAsJsonAsync(masterApi+"/CareLocationCreate",new{kind="Facility",name="Denied"}),HttpStatusCode.BadRequest);
            var codedWard=(await Json(await client.PostAsJsonAsync(masterApi+"/CareLocationCreate",new{kind="Ward",name="Synthetic coded ward",code="r07a"}))).GetGuid();
            var codeRow=Assert.Single((await Json(await client.PostAsJsonAsync(masterApi+"/CareLocationList",new{kind="Ward",search="R07A"}))).GetProperty("data").EnumerateArray());
            Assert.Equal("R07A",codeRow.GetProperty("code").GetString());
            await Expect(await client.PostAsJsonAsync(masterApi+"/CareLocationCreate",new{kind="Ward",name="Duplicate code",code="R07A"}),HttpStatusCode.BadRequest);
            await Expect(await client.PostAsJsonAsync(masterApi+"/CareLocationCreate",new{kind="Ward",name="Invalid code",code="A-1"}),HttpStatusCode.BadRequest);
            await Expect(await client.PostAsJsonAsync(masterApi+"/CareLocationEdit",new{kind="Ward",guid=codedWard,name="Synthetic coded ward",active=true,code="R07B",version=codeRow.GetProperty("version").GetString()}),HttpStatusCode.BadRequest);
            await Expect(await client.PostAsJsonAsync(masterApi+"/CareLocationEdit",new{kind="Ward",guid=codedWard,name="Synthetic coded ward",active=false,version=codeRow.GetProperty("version").GetString()}),HttpStatusCode.NoContent);
            var newRoom=(await Json(await client.PostAsJsonAsync(masterApi+"/CareLocationCreate",new{kind="Room",name="Synthetic HTTP room",parentGuid=wardId}))).GetGuid();
            var newBed=(await Json(await client.PostAsJsonAsync(masterApi+"/CareLocationCreate",new{kind="Bed",name="Synthetic HTTP bed",parentGuid=newRoom}))).GetGuid();
            Actor("hemo.admission");
            var admissionCaps=await Json(await client.GetAsync(admission+"/Capabilities"));
            Assert.True(admissionCaps.GetProperty("careBedLookup").GetBoolean());Assert.True(admissionCaps.GetProperty("locationHistory").GetBoolean());
            await Expect(await client.PostAsJsonAsync(masterApi+"/CareLocationCreate",new{kind="Ward",name="Denied"}),HttpStatusCode.Forbidden);
            var careChoice=Assert.Single((await Json(await client.PostAsJsonAsync(masterApi+"/CareBedLookup",new{roomGuid=newRoom}))).GetProperty("data").EnumerateArray());
            Assert.Equal(newBed,careChoice.GetProperty("bedGuid").GetGuid());
            var hierarchy=await Json(await client.PostAsJsonAsync(masterApi+"/CareBedLookup",new{includeHierarchy=true,pageSize=1}));
            Assert.False(string.IsNullOrWhiteSpace(hierarchy.GetProperty("facilityName").GetString()));
            Assert.Contains(hierarchy.GetProperty("wards").EnumerateArray(),x=>x.GetProperty("guid").GetGuid()==wardId);
            Assert.Empty(hierarchy.GetProperty("rooms").EnumerateArray());
            var selectedHierarchy=await Json(await client.PostAsJsonAsync(masterApi+"/CareBedLookup",new{includeHierarchy=true,wardGuid=wardId,roomGuid=newRoom}));
            Assert.Contains(selectedHierarchy.GetProperty("rooms").EnumerateArray(),x=>x.GetProperty("guid").GetGuid()==newRoom);
            Assert.Equal(newBed,Assert.Single(selectedHierarchy.GetProperty("data").EnumerateArray()).GetProperty("bedGuid").GetGuid());
            var outsideHierarchy=await Json(await client.PostAsJsonAsync(masterApi+"/CareBedLookup",new{includeHierarchy=true,wardGuid=Guid.NewGuid()}));
            Assert.Empty(outsideHierarchy.GetProperty("rooms").EnumerateArray());
            Assert.Empty(outsideHierarchy.GetProperty("data").EnumerateArray());
            await Expect(await client.PostAsJsonAsync(masterApi+"/CareLocationList",new{kind="Ward"}),HttpStatusCode.Forbidden);
            Assert.Equal("DEMO01",careChoice.GetProperty("wardCode").GetString());
            await Expect(await client.PostAsJsonAsync(admission,input with{HisNumber="",BedGuid=null}),HttpStatusCode.BadRequest);
            var autoResponses=await Task.WhenAll(Enumerable.Range(0,4).Select(_=>client.PostAsJsonAsync(admission,input with{HisNumber="",BedGuid=newBed})));
            var automaticIds=new List<Guid>();
            foreach(var autoResponse in autoResponses)
                automaticIds.Add((await Json(autoResponse,HttpStatusCode.Created)).GetGuid());
            var autoNumbers=new List<string>();
            foreach(var autoId in automaticIds)
                autoNumbers.Add((await Json(await client.GetAsync(admission+"/"+autoId))).GetProperty("hisNumber").GetString()!);
            var expectedPrefix=Application.Core.PatientAdmission_core.ClinicalCaseNumber.Prefix(hospitalCode,"DEMO01",DateTime.UtcNow);
            Assert.Equal(4,autoNumbers.Distinct().Count());
            Assert.Equal(Enumerable.Range(1,4).Select(n=>expectedPrefix+n.ToString("D6",CultureInfo.InvariantCulture)),autoNumbers.OrderBy(n=>n,StringComparer.Ordinal));
            await Expect(await client.PostAsJsonAsync(admission,input with{HisNumber=autoNumbers[0],BedGuid=newBed}),HttpStatusCode.BadRequest);
            var careId=(await Json(await client.PostAsJsonAsync(admission,input with{HisNumber="FIX-HTTP-CARE",BedGuid=newBed}),HttpStatusCode.Created)).GetGuid();
            var careDetail=await Json(await client.GetAsync(admission+"/"+careId));
            Assert.Equal(newBed,careDetail.GetProperty("bedGuid").GetGuid());Assert.Equal("Synthetic HTTP room",careDetail.GetProperty("roomName").GetString());
            var careHistory=await Json(await client.GetAsync(admission+"/"+careId+"/LocationHistory"));
            Assert.Equal("Initial",Assert.Single(careHistory.GetProperty("data").EnumerateArray()).GetProperty("action").GetString());
            Actor("hemo.viewer");
            await Expect(await client.PostAsJsonAsync(masterApi+"/CareBedLookup",new{}),HttpStatusCode.Forbidden);
            await Json(await client.GetAsync(admission+"/"+careId+"/LocationHistory"));
            Actor(masterManager);await Expect(await client.GetAsync(admission+"/"+careId+"/LocationHistory"),HttpStatusCode.Forbidden);
            // R05 references: real HTTP grants, server-owned snapshots and existing equipment interlocks.
            Assert.True((await Json(await client.PostAsJsonAsync("/Identity/RoleAccess/CheckPagePermission",new{Menu=HemoMasterDataDemoSeed.ReferencePath}))).GetBoolean());
            var alerts=await Json(await client.PostAsJsonAsync(masterApi+"/ReferenceCatalogList",new{kind="AdmissionAlert"}));
            Assert.Equal(4,alerts.GetProperty("data").GetArrayLength());
            var allergyAlert=alerts.GetProperty("data").EnumerateArray().Single(x=>x.GetProperty("category").GetString()=="Allergy");
            var alertId=allergyAlert.GetProperty("guid").GetGuid();var alertVersion=allergyAlert.GetProperty("version").GetString();
            await Expect(await client.PostAsJsonAsync(masterApi+"/ReferenceCatalogEdit",new{kind="AdmissionAlert",guid=alertId,name="Synthetic local label",active=false,version=alertVersion}),HttpStatusCode.BadRequest);
            await Expect(await client.PostAsJsonAsync(masterApi+"/ReferenceCatalogCreate",new{kind="AdmissionAlert",name="Invalid",category="Other"}),HttpStatusCode.BadRequest);
            await Expect(await client.PostAsJsonAsync(masterApi+"/ReferenceCatalogCreate",new{kind="AdmissionAlert",name="Duplicate",category="Allergy"}),HttpStatusCode.BadRequest);
            await Expect(await client.PostAsJsonAsync(masterApi+"/ReferenceCatalogEdit",new{kind="AdmissionAlert",guid=alertId,name="Synthetic local label",active=true,version=alertVersion}),HttpStatusCode.NoContent);
            Actor("hemo.admission");
            Assert.True((await Json(await client.GetAsync(admission+"/Capabilities"))).GetProperty("admissionAlertLookup").GetBoolean());
            var alertChoices=await Json(await client.PostAsJsonAsync(masterApi+"/AdmissionAlertLookup",new{}));
            Assert.Contains(alertChoices.EnumerateArray(),x=>x.GetProperty("code").GetString()=="Allergy"&&x.GetProperty("name").GetString()=="Synthetic local label");
            await Expect(await client.PostAsJsonAsync(masterApi+"/ReferenceCatalogEdit",new{kind="AdmissionAlert",guid=alertId,name="Denied",active=true,version=alertVersion}),HttpStatusCode.Forbidden);
            Actor("hemo.viewer");
            await Expect(await client.PostAsJsonAsync(masterApi+"/AdmissionAlertLookup",new{}),HttpStatusCode.Forbidden);
            Actor(masterManager);
            var typeGuid=(await Json(await client.PostAsJsonAsync(masterApi+"/ReferenceCatalogCreate",new{kind="AdmissionType",name="Synthetic urgent admission",category="Emergency"}))).GetGuid();
            var typeRow=Assert.Single((await Json(await client.PostAsJsonAsync(masterApi+"/ReferenceCatalogList",new{kind="AdmissionType",search="Synthetic urgent"}))).GetProperty("data").EnumerateArray());
            Assert.Equal("Emergency",typeRow.GetProperty("category").GetString());
            Actor("hemo.admission");
            Assert.True((await Json(await client.GetAsync(admission+"/Capabilities"))).GetProperty("admissionTypeLookup").GetBoolean());
            Assert.Contains((await Json(await client.PostAsJsonAsync(masterApi+"/AdmissionTypeLookup",new{}))).GetProperty("data").EnumerateArray(),x=>x.GetProperty("guid").GetGuid()==typeGuid);
            await Expect(await client.PostAsJsonAsync(masterApi+"/ReferenceCatalogCreate",new{kind="AdmissionType",name="Denied",category="Emergency"}),HttpStatusCode.Forbidden);
            var catalogDoctor=Assert.Single((await Json(await client.PostAsJsonAsync(masterApi+"/PhysicianLookup",new{}))).GetProperty("data").EnumerateArray().Where(x=>x.GetProperty("userGuid").GetGuid()==actors["hemo.doctor"].User));
            var catalogInput=input with{UseCatalog=true,HisNumber="",BedGuid=newBed,PhysicianUserGuid=catalogDoctor.GetProperty("userGuid").GetGuid(),AdmissionTypeGuid=typeGuid,Allergy=true,Leukoreduced=true,Alloantibody=false,Irradiated=false,Notes="Synthetic admission warning note"};
            await Expect(await client.PostAsJsonAsync(admission,catalogInput with{HisNumber="FIX-OVERRIDE"}),HttpStatusCode.BadRequest);
            await Expect(await client.PostAsJsonAsync(admission,catalogInput with{BedGuid=null,HisNumber="FIX-MISSING-BED"}),HttpStatusCode.BadRequest);
            await Expect(await client.PostAsJsonAsync(admission,catalogInput with{PhysicianUserGuid=null}),HttpStatusCode.BadRequest);
            await Expect(await client.PostAsJsonAsync(admission,catalogInput with{AdmissionTypeGuid=null}),HttpStatusCode.BadRequest);
            await Expect(await client.PostAsJsonAsync(admission,catalogInput with{Insurance="Unlinked insurance"}),HttpStatusCode.BadRequest);
            var catalogAdmission=(await Json(await client.PostAsJsonAsync(admission,catalogInput),HttpStatusCode.Created)).GetGuid();
            var catalogDetail=await Json(await client.GetAsync(admission+"/"+catalogAdmission));
            Assert.StartsWith(expectedPrefix,catalogDetail.GetProperty("hisNumber").GetString());
            Assert.Equal(newBed,catalogDetail.GetProperty("bedGuid").GetGuid());
            Assert.Equal(actors["hemo.doctor"].User,catalogDetail.GetProperty("physicianUserGuid").GetGuid());
            Assert.Equal(typeGuid,catalogDetail.GetProperty("admissionTypeGuid").GetGuid());
            Assert.Equal("Pending",catalogDetail.GetProperty("identityStatus").GetString());
            Actor("hemo.nurse");
            var nurseCatalogDetail=await Json(await client.GetAsync(admission+"/"+catalogAdmission));
            Assert.True(nurseCatalogDetail.GetProperty("allergy").GetBoolean());
            Assert.False(nurseCatalogDetail.GetProperty("alloantibody").GetBoolean());
            Assert.True(nurseCatalogDetail.GetProperty("leukoreduced").GetBoolean());
            Assert.False(nurseCatalogDetail.GetProperty("irradiated").GetBoolean());
            Assert.Equal("Synthetic admission warning note",nurseCatalogDetail.GetProperty("notes").GetString());
            var nurseCatalogList=await Json(await client.PostAsJsonAsync(admission+"/BindPaging",new{status="Active",search=catalogDetail.GetProperty("hisNumber").GetString()}));
            Assert.Equal(catalogAdmission,Assert.Single(nurseCatalogList.GetProperty("data").EnumerateArray()).GetProperty("guid").GetGuid());
            Actor("hemo.admission");
            var typedId=(await Json(await client.PostAsJsonAsync(admission,input with{HisNumber="FIX-R07-TYPED",AdmissionType="Inpatient",AdmissionTypeGuid=typeGuid}),HttpStatusCode.Created)).GetGuid();
            var typedDetail=await Json(await client.GetAsync(admission+"/"+typedId));
            Assert.Equal(typeGuid,typedDetail.GetProperty("admissionTypeGuid").GetGuid());
            Assert.Equal("Emergency",typedDetail.GetProperty("admissionType").GetString());
            Assert.Equal("Synthetic urgent admission",typedDetail.GetProperty("admissionTypeName").GetString());
            await Expect(await client.PostAsJsonAsync(admission,input with{HisNumber="FIX-R07-BAD-TYPE",AdmissionTypeGuid=Guid.NewGuid()}),HttpStatusCode.BadRequest);
            Actor(masterManager);
            await Expect(await client.PostAsJsonAsync(masterApi+"/ReferenceCatalogEdit",new{kind="AdmissionType",guid=typeGuid,name="Synthetic retired admission",active=false,version=typeRow.GetProperty("version").GetString()}),HttpStatusCode.NoContent);
            Actor("hemo.admission");
            Assert.DoesNotContain((await Json(await client.PostAsJsonAsync(masterApi+"/AdmissionTypeLookup",new{}))).GetProperty("data").EnumerateArray(),x=>x.GetProperty("guid").GetGuid()==typeGuid);
            await Expect(await client.PostAsJsonAsync(admission,input with{HisNumber="FIX-R07-INACTIVE-TYPE",AdmissionTypeGuid=typeGuid}),HttpStatusCode.BadRequest);
            Assert.Equal("Synthetic urgent admission",(await Json(await client.GetAsync(admission+"/"+typedId))).GetProperty("admissionTypeName").GetString());
            Actor("hemo.viewer");
            await Expect(await client.PostAsJsonAsync(masterApi+"/AdmissionTypeLookup",new{}),HttpStatusCode.Forbidden);
            Actor(masterManager);
            var refInsurance=Assert.Single((await Json(await client.PostAsJsonAsync(masterApi+"/ReferenceCatalogList",new{kind="Insurance"}))).GetProperty("data").EnumerateArray());
            var insuranceId=refInsurance.GetProperty("guid").GetGuid();
            var refSupply=Assert.Single((await Json(await client.PostAsJsonAsync(masterApi+"/ReferenceCatalogList",new{kind="SupplySource"}))).GetProperty("data").EnumerateArray());
            var supplyId=refSupply.GetProperty("guid").GetGuid();
            await Expect(await client.PostAsJsonAsync(masterApi+"/InsuranceLookup",new{}),HttpStatusCode.Forbidden);
            await Expect(await client.PostAsJsonAsync(masterApi+"/BankEquipmentLookup",new{purpose="Receive"}),HttpStatusCode.Forbidden);
            Actor("hemo.admission");
            Assert.True((await Json(await client.GetAsync(admission+"/Capabilities"))).GetProperty("insuranceLookup").GetBoolean());
            Assert.Equal(insuranceId,Assert.Single((await Json(await client.PostAsJsonAsync(masterApi+"/InsuranceLookup",new{}))).GetProperty("data").EnumerateArray()).GetProperty("guid").GetGuid());
            await Expect(await client.PostAsJsonAsync(masterApi+"/ReferenceCatalogList",new{kind="Insurance"}),HttpStatusCode.Forbidden);
            var insuredId=(await Json(await client.PostAsJsonAsync(admission,input with{HisNumber="FIX-HTTP-INS",Insurance="Untrusted",InsuranceGuid=insuranceId}),HttpStatusCode.Created)).GetGuid();
            var insuredDetail=await Json(await client.GetAsync(admission+"/"+insuredId));
            Assert.Equal(insuranceId,insuredDetail.GetProperty("insuranceGuid").GetGuid());Assert.Equal("بیمه آموزشی R05",insuredDetail.GetProperty("insurance").GetString());
            Actor("hemo.bloodbank");
            var refCaps=await Json(await client.GetAsync(bankApi+"/Capabilities"));
            Assert.True(refCaps.GetProperty("supplySourceLookup").GetBoolean());Assert.True(refCaps.GetProperty("receiveEquipmentLookup").GetBoolean());Assert.True(refCaps.GetProperty("temperatureEquipmentLookup").GetBoolean());
            Assert.Equal(supplyId,Assert.Single((await Json(await client.PostAsJsonAsync(masterApi+"/SupplySourceLookup",new{}))).GetProperty("data").EnumerateArray()).GetProperty("guid").GetGuid());
            var refEquipment=(await Json(await client.PostAsJsonAsync(masterApi+"/BankEquipmentLookup",new{purpose="Receive",search="DEMO-ST07-FRIDGE"}))).GetProperty("data").EnumerateArray().Single();
            var refEquipmentId=refEquipment.GetProperty("guid").GetGuid();
            var referenceUnit=(await Json(await client.PostAsJsonAsync(bankApi+"/Receive",receive with{UnitCode="FIX-HTTP-REF",SupplySource="Untrusted",EquipmentCode="WRONG-CODE",SupplySourceGuid=supplyId,EquipmentGuid=refEquipmentId,ReceivedAt=DateTimeOffset.UtcNow.AddMinutes(-1),ExpiresAt=DateTimeOffset.UtcNow.AddDays(1)}),HttpStatusCode.Created)).GetGuid();
            var referenceUnitDetail=Read<UnitDetail>(await Json(await client.GetAsync(bankApi+"/Unit/"+referenceUnit)));
            Assert.Equal(supplyId,referenceUnitDetail.Unit.SupplySourceGuid);Assert.Equal("منبع تأمین آموزشی R05",referenceUnitDetail.Unit.SupplySource);
            Assert.Equal(refEquipmentId,referenceUnitDetail.Unit.EquipmentGuid);Assert.Equal("DEMO-ST07-FRIDGE",referenceUnitDetail.Unit.EquipmentCode);
            Actor("hemo.viewer");
            await Expect(await client.PostAsJsonAsync(masterApi+"/InsuranceLookup",new{}),HttpStatusCode.Forbidden);
            await Expect(await client.PostAsJsonAsync(masterApi+"/SupplySourceLookup",new{}),HttpStatusCode.Forbidden);
            if(browserEnabled)
            {
                // Pass ephemeral credentials through stdin only. Never write them to disk, command line or logs.
                var sessions=new[]{"hemo.dashboard.manager","hemo.admission","hemo.viewer","hemo.admin","hemo.bloodbank","hemo.nurse"}.ToDictionary(
                    name=>name,name=>new{token=Token(name),role=actors[name].Role});
                using var browser=new Process{StartInfo=new ProcessStartInfo("node"){
                    UseShellExecute=false,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true}};
                browser.StartInfo.ArgumentList.Add(browserScript!);
                Assert.True(browser.Start());
                var stdout=browser.StandardOutput.ReadToEndAsync();
                var stderr=browser.StandardError.ReadToEndAsync();
                try
                {
                    await browser.StandardInput.WriteAsync(JsonSerializer.Serialize(sessions));
                    browser.StandardInput.Close();
                    using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(4));
                    await browser.WaitForExitAsync(timeout.Token);
                    var browserOutput=await stdout;var browserError=await stderr;
                    // The runner reports only scenario labels and sanitized errors.
                    output.WriteLine(browserOutput);
                    Assert.True(browser.ExitCode==0,browserError);
                    Assert.Contains("R03_BROWSER_PASS",browserOutput);
                    Console.WriteLine(browserOutput);
                }
                finally{if(!browser.HasExited)browser.Kill(entireProcessTree:true);}
            }
        }
        finally
        {
            if(started)await app.StopAsync();
            using var scope=app.Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.EnsureDeletedAsync();
        }
    }
}
