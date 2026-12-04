using Application.Common.Exceptions;
using Application.Core.MasterData_core;
using Application.Repository.Webservice;
namespace Application.Core.User_core.Commands.UpdateUser;

public record UpdateUserCommand : IRequest, IMapFrom<User>
{
    [PropConfig("نام کاربری", 16)] public string Username { get; init; }

    [PropConfig("نام")] public string FirstName { get; init; }

    [PropConfig("نام خانوادگی")] public string LastName { get; init; }
    [PropConfig("موبایل", 16)] public string? Mobile { get; init; }

    [PropConfig("ایمیل", 64)] public string? Email { get; init; }
    [PropConfig("رمز عبور")] public string Password2 { get; set; }
    [PropConfig("کلید")] public Guid GUID { get; init; }
    
    [PropConfig("کد ملی", MaxLenght: 10)]
    public string? Nationalcode { get; set; }
    public void Mapping(Profile profile)
    {
        profile.CreateMap<UpdateUserCommand, User>();
    }
}

public class UpdateUserCommandHandler : IRequestHandler<UpdateUserCommand>
{
    private readonly UserService UserService;

    private readonly UserRoleService roles;
    private readonly Shahkar shahkar;
    public UpdateUserCommandHandler(UserService UserService,UserRoleService roles,Shahkar shahkar)
    {
        this.UserService = UserService;
        this.roles=roles;this.shahkar=shahkar;
    }

    public async Task Handle(UpdateUserCommand request, CancellationToken cancellationToken)
    {
        var OldEntity = await UserService.Table
            .FindAsync(request.GUID, cancellationToken);

        Guard.Against.NotFound(request.GUID, OldEntity);

        var actor=await roles.GetUserRoleInfo();
        if(await HemoAdminPolicy.IsAdmin(roles.db,actor,cancellationToken))
        {
            await HemoAdminPolicy.RequireUser(roles.db,actor,request.GUID,cancellationToken);
            // Do not change login identifier: OTP rows and existing company login depend on it.
            if(!string.Equals(request.Username?.Trim(),OldEntity.Username,StringComparison.OrdinalIgnoreCase))
                throw new ServiceExeption("تغییر نام کاربری مجاز نیست.");
            var email=string.IsNullOrWhiteSpace(request.Email)?null:request.Email.Trim().ToLowerInvariant();
            if(string.IsNullOrWhiteSpace(request.FirstName)||string.IsNullOrWhiteSpace(request.LastName)||
               (email!=null&&await UserService.db.User.IgnoreQueryFilters().AnyAsync(u=>u.GUID!=request.GUID&&u.Email==email,cancellationToken)))
                throw new ServiceExeption("اطلاعات کاربر معتبر نیست یا ایمیل تکراری است.");
            var mobileChanged=OldEntity.Mobile!=request.Mobile||OldEntity.Nationalcode!=request.Nationalcode;
            if(mobileChanged&&!await shahkar.CheckForProvisioning(request.Nationalcode!,request.Mobile!,true))
                throw new ServiceExeption("کد ملی و شماره موبایل مطابقت ندارد.");
            var reset=!string.IsNullOrEmpty(request.Password2)&&request.Password2!="*********";
            if(reset&&(request.Password2.Length<12||request.Password2.Length>256||
                       await UserService.db.PasswordBlockList.AnyAsync(p=>p.Password==request.Password2,cancellationToken)))
                throw new ServiceExeption("رمز عبور معتبر نیست.");
            OldEntity.FirstName=request.FirstName.Trim();OldEntity.LastName=request.LastName.Trim();
            OldEntity.Email=email;OldEntity.Mobile=request.Mobile;OldEntity.Nationalcode=request.Nationalcode;
            if(mobileChanged)OldEntity.MobileIsConfirm=false;
            if(reset){OldEntity.Password=UserService.HashPassword(OldEntity.GUID,request.Password2);OldEntity.ForceChangePassword=true;}
            if(mobileChanged||reset)
            {
                foreach(var otp in await UserService.db.OTP.Where(o=>o.Username==OldEntity.Username&&!o.Used).ToListAsync(cancellationToken))otp.Used=true;
            }
            await UserService.SaveChangesAsync(cancellationToken);
            if(mobileChanged||reset)UserService.Logout(OldEntity.GUID,true);
            return;
        }
        UserService.mapper.Map(request, OldEntity);

        if (!request.Password2.Contains("*******"))
        {
            OldEntity.Password = UserService.HashPassword(OldEntity.GUID, request.Password2);
            OldEntity.ForceChangePassword = true;
        }

        await UserService.SaveChangesAsync(cancellationToken);
    }
}