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
    }
    public async Task<Ok<Dictionary<string,bool>>> Capabilities(ISender sender,CancellationToken ct)=>TypedResults.Ok(await sender.Send(new PhysicianCapabilitiesQuery(),ct));
    public async Task<Ok<PaginatedList<PhysicianProfileRow>>> List(ISender sender,PhysicianProfilesQuery query,CancellationToken ct)=>TypedResults.Ok(await sender.Send(query,ct));
    public async Task<Ok<PaginatedList<PhysicianCandidate>>> Candidates(ISender sender,PhysicianCandidatesQuery query,CancellationToken ct)=>TypedResults.Ok(await sender.Send(query,ct));
    public async Task<Ok<PaginatedList<PhysicianLookupRow>>> Lookup(ISender sender,PhysicianLookupQuery query,CancellationToken ct)=>TypedResults.Ok(await sender.Send(query,ct));
    public async Task<Ok<Guid>> Create(ISender sender,CreatePhysicianProfileCommand command,CancellationToken ct)=>TypedResults.Ok(await sender.Send(command,ct));
    public async Task<NoContent> Edit(ISender sender,EditPhysicianProfileCommand command,CancellationToken ct){await sender.Send(command,ct);return TypedResults.NoContent();}
}
