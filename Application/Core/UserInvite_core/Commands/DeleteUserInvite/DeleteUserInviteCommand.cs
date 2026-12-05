
using Application.Common.Models;
using Application.Common.Exceptions;
using Application.Core.MasterData_core;

namespace Application.Core.UserInvite_core.Commands.DeleteUserInvite;

public record DeleteUserInviteCommand(Guid GUID) : IRequest;

public class DeleteUserInviteCommandHandler : IRequestHandler<DeleteUserInviteCommand>
{
    private UserInviteService UserInviteService;
    private UserRoleService UserRoleService;

    public DeleteUserInviteCommandHandler(UserInviteService userInviteService, UserRoleService userRoleService)
    {
        UserInviteService = userInviteService;
        UserRoleService = userRoleService;
    }

    public async Task Handle(DeleteUserInviteCommand request, CancellationToken cancellationToken)
    {
        UserRoleInfo userRoleInfo = await UserRoleService.GetUserRoleInfo();
        
        if(await HemoAdminPolicy.IsAdmin(UserInviteService.db,userRoleInfo,cancellationToken))
        {
            var managed=HemoAdminPolicy.ManagedUsers(UserInviteService.db,userRoleInfo);
            var invite=await UserInviteService.Table.SingleOrDefaultAsync(i=>i.GUID==request.GUID&&i.OrgLocationGUID==userRoleInfo.OrgLocationGUID&&managed.Any(u=>u.GUID==i.UserGUID)&&i.UserAccepted!=true,cancellationToken);
            if(invite==null)throw new ForbiddenAccessException();
            UserInviteService.Table.Remove(invite);
            await UserInviteService.SaveChangesAsync(cancellationToken);
            return;
        }

        var entity = await UserInviteService.Table.FirstOrDefaultAsync(a=>a.GUID==request.GUID&&a.OrgLocation.Path.StartsWith(userRoleInfo.OrgLocationPath),cancellationToken);
        
        Guard.Against.NotFound(request.GUID, entity);

        UserInviteService.Table.Remove(entity);

        await UserInviteService.SaveChangesAsync(cancellationToken);
    }

}

