
using Application.Common.Models;
using Application.Core.MasterData_core;

namespace Application.Core.MenuApi_core.Queries;

public record MenuApiWithPaginationQuery : PageFilter<MenuApi, MenuApiWithPaginationDTO>
{

}

public record MenuApiWithPaginationDTO : IMapFrom<MenuApi>
{

    [PropConfig("منو")]
    public string MenuName { get; init; }

    [PropConfig("سرویس")]
    public string ApiName { get; init; }
    
    [PropConfig("آدرس سرویس")]
    public string ApiAddress { get; init; }
    [PropConfig("متد")]
    public string ApiMethod{ get; init; }

    [PropConfig("کلید")]
    public Guid GUID { get; init; }


    public void Mapping(Profile profile)
    {
        profile.CreateMap<MenuApi, MenuApiWithPaginationDTO>()
            .ForMember(dest=>dest.MenuName,opt=>opt.MapFrom(a=>a.Menu.label))
            .ForMember(dest=>dest.ApiName,opt=>opt.MapFrom(a=>a.Api.Title))
            .ForMember(dest=>dest.ApiAddress,opt=>opt.MapFrom(a=>a.Api.UpstreamPathTemplate))
            .ForMember(dest=>dest.ApiMethod,opt=>opt.MapFrom(a=>a.Api.APITypeName))

            ;
    }
}

public class
    MenuApiWithPaginationQueryHandler : IRequestHandler<MenuApiWithPaginationQuery,
    PaginatedList<MenuApiWithPaginationDTO>>
{
    private MenuApiService MenuApiService;
    private readonly UserRoleService roles;
    public MenuApiWithPaginationQueryHandler(MenuApiService MenuApiService,UserRoleService roles)
    {
        this.MenuApiService = MenuApiService;
        this.roles=roles;
    }

    public async Task<PaginatedList<MenuApiWithPaginationDTO>> Handle(MenuApiWithPaginationQuery request,
        CancellationToken cancellationToken)
    {
        IQueryable<MenuApi> queryable = MenuApiService.Table;
        var actor=await roles.GetUserRoleInfo();
        if(await HemoAdminPolicy.IsAdmin(MenuApiService.db,actor,cancellationToken))
        {
            HemoAdminPolicy.RequireInspectionFields(request,"menu.label","api.title","api.upstreamPathTemplate","api.apiTypeName");
            queryable=HemoAdminPolicy.InspectableLinks(MenuApiService.db,actor);
        }
        return await request.ToPaging( queryable,MenuApiService.mapper);
    }
}

