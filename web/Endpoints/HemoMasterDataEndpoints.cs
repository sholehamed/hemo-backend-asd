using Application.Common.Models;
using Application.Repository.Services;
using Application.Common.Utility.Security;
using Application.Core.MasterData_core;
using Microsoft.AspNetCore.Http.HttpResults;
namespace Web.Endpoints;

public class HemoMasterData:EndpointGroupBase
{
    public override void Map(WebApplication app)
    {
        var group=app.MapGroup(this).RequireAuthorization()
            .AddEndpointFilter(async(context,next)=>{
                var http=context.HttpContext;
                var auth=http.RequestServices.GetRequiredService<AuthService>();
                var users=http.RequestServices.GetRequiredService<UserService>();
                var key=http.User.FindFirst("TokenKey")?.Value;
                if(auth.GetTokenExpireDate() is not DateTime expires||expires<=DateTime.Now||!Guid.TryParse(key,out _)||!users.CheckToken(key!))
                    return Results.Unauthorized();
                return await next(context);
            });
        group.MapGet("Capabilities",Capabilities).WithName("HEMO.MasterData.Capabilities");
        group.MapPost("PhysicianList",List).WithName("HEMO.MasterData.PhysicianList");
        group.MapPost("PhysicianCandidates",Candidates).WithName("HEMO.MasterData.PhysicianCandidates");
        group.MapPost("PhysicianLookup",Lookup).WithName("HEMO.MasterData.PhysicianLookup");
        group.MapPost("PhysicianCreate",Create).WithName("HEMO.MasterData.PhysicianCreate");
        group.MapPost("PhysicianEdit",Edit).WithName("HEMO.MasterData.PhysicianEdit");
        group.MapPost("CareLocationList",CareList).WithName("HEMO.MasterData.CareLocationList");
        group.MapPost("CareLocationCreate",CareCreate).WithName("HEMO.MasterData.CareLocationCreate");
        group.MapPost("CareLocationEdit",CareEdit).WithName("HEMO.MasterData.CareLocationEdit");
        group.MapPost("CareBedLookup",CareLookup).WithName("HEMO.MasterData.CareBedLookup");
        group.MapPost("ReferenceCatalogList",ReferenceCatalogList).WithName("HEMO.MasterData.ReferenceCatalogList");
        group.MapPost("ReferenceCatalogCreate",ReferenceCatalogCreate).WithName("HEMO.MasterData.ReferenceCatalogCreate");
        group.MapPost("ReferenceCatalogEdit",ReferenceCatalogEdit).WithName("HEMO.MasterData.ReferenceCatalogEdit");
        group.MapPost("AdmissionAlertLookup",AdmissionAlertLookup).WithName("HEMO.MasterData.AdmissionAlertLookup");
        group.MapPost("AdmissionTypeLookup",AdmissionTypeLookup).WithName("HEMO.MasterData.AdmissionTypeLookup");
        group.MapPost("InsuranceLookup",InsuranceLookup).WithName("HEMO.MasterData.InsuranceLookup");
        group.MapPost("SupplySourceLookup",SupplySourceLookup).WithName("HEMO.MasterData.SupplySourceLookup");
        group.MapPost("BankEquipmentLookup",BankEquipmentLookup).WithName("HEMO.MasterData.BankEquipmentLookup");
    }
    public async Task<Ok<PaginatedList<ReferenceCatalogRow>>> ReferenceCatalogList(ISender sender,ReferenceCatalogListQuery input,CancellationToken ct)=>TypedResults.Ok(await sender.Send(input,ct));
    public async Task<Ok<Guid>> ReferenceCatalogCreate(ISender sender,ReferenceCatalogCreateCommand input,CancellationToken ct)=>TypedResults.Ok(await sender.Send(input,ct));
    public async Task<NoContent> ReferenceCatalogEdit(ISender sender,ReferenceCatalogEditCommand input,CancellationToken ct){await sender.Send(input,ct);return TypedResults.NoContent();}
    public async Task<Ok<IReadOnlyList<AdmissionAlertDefinition>>> AdmissionAlertLookup(ISender sender,CancellationToken ct)=>TypedResults.Ok(await sender.Send(new AdmissionAlertLookupQuery(),ct));
    public async Task<Ok<PaginatedList<ReferenceChoice>>> AdmissionTypeLookup(ISender sender,AdmissionTypeLookupQuery input,CancellationToken ct)=>TypedResults.Ok(await sender.Send(input,ct));
    public async Task<Ok<PaginatedList<ReferenceChoice>>> InsuranceLookup(ISender sender,InsuranceLookupQuery input,CancellationToken ct)=>TypedResults.Ok(await sender.Send(input,ct));
    public async Task<Ok<PaginatedList<ReferenceChoice>>> SupplySourceLookup(ISender sender,SupplySourceLookupQuery input,CancellationToken ct)=>TypedResults.Ok(await sender.Send(input,ct));
    public async Task<Ok<PaginatedList<EquipmentChoice>>> BankEquipmentLookup(ISender sender,BankEquipmentLookupQuery input,CancellationToken ct)=>TypedResults.Ok(await sender.Send(input,ct));
    public async Task<Ok<PaginatedList<CareLocationRow>>> CareList(ISender sender,CareLocationListQuery query,CancellationToken ct)=>TypedResults.Ok(await sender.Send(query,ct));
    public async Task<Ok<CareBedLookupPage>> CareLookup(ISender sender,CareBedLookupQuery query,CancellationToken ct)=>TypedResults.Ok(await sender.Send(query,ct));
    public async Task<Ok<Guid>> CareCreate(ISender sender,CareLocationCreateCommand command,CancellationToken ct)=>TypedResults.Ok(await sender.Send(command,ct));
    public async Task<NoContent> CareEdit(ISender sender,CareLocationEditCommand command,CancellationToken ct){await sender.Send(command,ct);return TypedResults.NoContent();}
    public async Task<Ok<Dictionary<string,bool>>> Capabilities(ISender sender,CancellationToken ct)=>TypedResults.Ok(await sender.Send(new PhysicianCapabilitiesQuery(),ct));
    public async Task<Ok<PaginatedList<PhysicianProfileRow>>> List(ISender sender,PhysicianProfilesQuery query,CancellationToken ct)=>TypedResults.Ok(await sender.Send(query,ct));
    public async Task<Ok<PaginatedList<PhysicianCandidate>>> Candidates(ISender sender,PhysicianCandidatesQuery query,CancellationToken ct)=>TypedResults.Ok(await sender.Send(query,ct));
    public async Task<Ok<PaginatedList<PhysicianLookupRow>>> Lookup(ISender sender,PhysicianLookupQuery query,CancellationToken ct)=>TypedResults.Ok(await sender.Send(query,ct));
    public async Task<Ok<Guid>> Create(ISender sender,CreatePhysicianProfileCommand command,CancellationToken ct)=>TypedResults.Ok(await sender.Send(command,ct));
    public async Task<NoContent> Edit(ISender sender,EditPhysicianProfileCommand command,CancellationToken ct){await sender.Send(command,ct);return TypedResults.NoContent();}
}
