
using Application.Common.Exceptions;
using Application.Common.Models;
using Application.Core.MasterData_core;

namespace Application.Core.UserRole_core.Commands.DeleteUserRole;

public record DeleteUserRoleCommand(Guid GUID) : IRequest;

public class DeleteUserRoleCommandHandler : IRequestHandler<DeleteUserRoleCommand>
{
    private UserRoleService UserRoleService;
    private OrgLocationService OrgLocationService;
    private RoleService RoleService;

    public DeleteUserRoleCommandHandler(UserRoleService userRoleService, OrgLocationService orgLocationService, RoleService roleService)
    {
        UserRoleService = userRoleService;
        OrgLocationService = orgLocationService;
        RoleService = roleService;
    }

    public async Task Handle(DeleteUserRoleCommand request, CancellationToken cancellationToken)
    {
        UserRoleInfo userRoleInfo = await UserRoleService.GetUserRoleInfo();
        var entity = await UserRoleService.Table
            .FindAsync(new object[] { request.GUID }, cancellationToken);

        Guard.Against.NotFound(request.GUID, entity);
        if (entity.OrgLocationGUID != userRoleInfo.OrgLocationGUID&& !userRoleInfo.IsSuperAdmin)
        {
            throw new ServiceExeption("خطای امنیتی رخ داده است");
        }
        await RoleService.RoleIsValid(entity.RoleGUID);
        if(await HemoAdminPolicy.IsAdmin(UserRoleService.db,userRoleInfo,cancellationToken))
        {
            await HemoAdminPolicy.RequireAssignment(UserRoleService.db,userRoleInfo,entity.UserGUID,entity.RoleGUID,entity.OrgLocationGUID,cancellationToken);
            var user=await UserRoleService.db.User.SingleAsync(u=>u.GUID==entity.UserGUID,cancellationToken);
            if(!HemoAdminPolicy.IsProvisionedUser(user,userRoleInfo.OrgLocationGUID)&&
               !await UserRoleService.Table.AnyAsync(r=>r.UserGUID==entity.UserGUID&&r.GUID!=entity.GUID,cancellationToken))
                throw new ServiceExeption("برای حساب قدیمی، آخرین نقش را حذف نکنید؛ حساب را مسدود کنید.");
        }

        bool CheckHasAccessToChild = await OrgLocationService.HasAccessToChild(userRoleInfo.OrgLocationGUID, entity.OrgLocationGUID);
        if (!CheckHasAccessToChild)
        {
            throw new ServiceExeption("دسترسی غیرمجاز اطلاعات");
        }

        // Cover assignments made before the first-assignment marker was introduced.
        var assignedUser=await UserRoleService.db.User.SingleOrDefaultAsync(u=>u.GUID==entity.UserGUID,cancellationToken);
        if(assignedUser!=null&&assignedUser.ConvertID==HemoAdminPolicy.UserMarker(entity.OrgLocationGUID))
            assignedUser.ConvertID=HemoAdminPolicy.AssignedUserMarker(entity.OrgLocationGUID);
        UserRoleService.Table.Remove(entity);

        await UserRoleService.SaveChangesAsync(cancellationToken);
    }

}

