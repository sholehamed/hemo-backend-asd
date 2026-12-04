
using Application.Common.Models;
using Application.Core.MasterData_core;

namespace Application.Core.OrgLocationType_core.Queries;

public record OrgLocationTypeWithPaginationQuery : PageFilter<OrgLocationType, OrgLocationTypeWithPaginationDTO>
{

}

public record OrgLocationTypeWithPaginationDTO : IMapFrom<OrgLocationType>
{

    [PropConfig("عنوان")]
    public string Name { get; init; }

    [PropConfig("کلید")]
    public Guid GUID { get; init; }


    public void Mapping(Profile profile)
    {
        profile.CreateMap<OrgLocationType, OrgLocationTypeWithPaginationDTO>();
    }
}

public class
    OrgLocationTypeWithPaginationQueryHandler : IRequestHandler<OrgLocationTypeWithPaginationQuery,
    PaginatedList<OrgLocationTypeWithPaginationDTO>>
{
    private OrgLocationTypeService OrgLocationTypeService;
    private readonly UserRoleService roles;
    public OrgLocationTypeWithPaginationQueryHandler(OrgLocationTypeService OrgLocationTypeService,UserRoleService roles)
    {
        this.OrgLocationTypeService = OrgLocationTypeService;
        this.roles=roles;
    }

    public async Task<PaginatedList<OrgLocationTypeWithPaginationDTO>> Handle(OrgLocationTypeWithPaginationQuery request,
        CancellationToken cancellationToken)
    {
        IQueryable<OrgLocationType> queryable = OrgLocationTypeService.Table;
        var actor=await roles.GetUserRoleInfo();
        if(await HemoAdminPolicy.IsAdmin(OrgLocationTypeService.db,actor,cancellationToken))
        {
            HemoAdminPolicy.RequireInspectionFields(request,"name");
            queryable=queryable.Where(t=>OrgLocationTypeService.db.OrgLocation.Any(o=>o.GUID==actor.OrgLocationGUID&&o.OrgLocationTypeGUIO==t.GUID));
        }
        return await request.ToPaging( queryable,OrgLocationTypeService.mapper);
    }
}

