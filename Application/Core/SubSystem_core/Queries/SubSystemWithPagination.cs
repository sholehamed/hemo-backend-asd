using Application.Common.Models;
using Application.Core.MasterData_core;

namespace Application.Core.SubSystem_core.Queries;

public record SubSystemWithPaginationQuery : PageFilter<SubSystem, SubSystemWithPaginationDTO>
{
}

public record SubSystemWithPaginationDTO : IMapFrom<SubSystem>
{
    [PropConfig("عنوان")] public string Name { get; init; }

    [PropConfig("آدرس سرویس")] public string Host { get; init; }

    [PropConfig("پورت سرویس")] public int Port { get; init; }

    [PropConfig("کلید")] public Guid GUID { get; init; }
    [PropConfig("فعال")] public bool Active { get; init; }
    
    public void Mapping(Profile profile)
    {
        profile.CreateMap<SubSystem, SubSystemWithPaginationDTO>();
    }
}

public class
    SubSystemWithPaginationQueryHandler : IRequestHandler<SubSystemWithPaginationQuery,
    PaginatedList<SubSystemWithPaginationDTO>>
{
    private readonly SubSystemService SubSystemService;

    private readonly UserRoleService roles;
    public SubSystemWithPaginationQueryHandler(SubSystemService SubSystemService,UserRoleService roles)
    {
        this.SubSystemService = SubSystemService;
        this.roles=roles;
    }

    public async Task<PaginatedList<SubSystemWithPaginationDTO>> Handle(SubSystemWithPaginationQuery request,
        CancellationToken cancellationToken)
    {
        IQueryable<SubSystem> queryable = SubSystemService.Table;
        var actor=await roles.GetUserRoleInfo();
        if(await HemoAdminPolicy.IsAdmin(SubSystemService.db,actor,cancellationToken))
        {
            HemoAdminPolicy.RequireInspectionFields(request,"name","host","port","active");
            queryable=queryable.Where(s=>HemoAdminPolicy.InspectableApis(SubSystemService.db,actor).Any(a=>a.SubSystemGUID==s.GUID));
        }
        return await request.ToPaging(queryable, SubSystemService.mapper);
    }
}