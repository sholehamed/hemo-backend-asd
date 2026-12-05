using Domain.Entities;
using Microsoft.EntityFrameworkCore;
namespace Infrastructure.Data;

public static class HemoAdminIamSeed
{
    public const string Root="/hemo/admin/iam";
    public const string Roles="/Identity/UserManagement/Role";
    public const string CreateRole=Roles+"/CreateRole/:pguid";
    public const string EditRole=Roles+"/ChangeRole/:guid";
    public const string Access=Roles+"/RoleAccess/:RoleGUID";
    public const string CreateAccess=Roles+"/RoleAccess/CreateRoleAccess/:RoleGUID";
    public const string Users="/Identity/UserManagement/User";
    public const string CreateUser=Users+"/CreateUser";
    public const string EditUser=Users+"/ChangeUser/:GUID";
    public const string UserRoles="/Identity/UserManagement/UserRole/:UserGuid";
    public const string CreateUserRole="/Identity/UserManagement/UserRole/CreateUserRole/:UserGuid";
    public const string EditUserRole="/Identity/UserManagement/UserRole/ChangeUserRole/:UserGuid/:GUID";
    public const string Invites="/Identity/UserManagement/UserInvite";
    public const string CreateInvite=Invites+"/CreateUserInvite";
    public const string SystemSettings="/Identity/SystemSetting";
    public const string Organization="/Identity/Organization";
    public const string Menus=SystemSettings+"/Menu";
    public const string Apis=SystemSettings+"/Api";
    public const string MenuApis=SystemSettings+"/MenuApi";
    public const string Subsystems=SystemSettings+"/SubSystem";
    public const string Organizations=Organization+"/OrgLocation";
    public const string OrganizationTypes=Organization+"/OrgLocationType";
    public const string EditOrganization=Organizations+"/ChangeOrgLocation/:GUID";
    public static readonly (string Path,string Label,bool Visible,(string Method,string Api)[] Apis)[] Pages=[
      (Roles,"نقش‌ها",true,[("post","/Identity/Role/BindPaging"),("get","/Identity/Role/RoleFindAllTree"),("delete","/Identity/Role/{Guid}"),("put","/Identity/RoleAccess/CopyRoleAccess")]),
      (CreateRole,"ثبت نقش",false,[("post","/Identity/Role")]),
      (EditRole,"ویرایش نقش",false,[("get","/Identity/Role/{Guid}"),("put","/Identity/Role")]),
      (Access,"دسترسی‌های نقش",false,[("post","/Identity/RoleAccess/BindPaging"),("delete","/Identity/RoleAccess/{Guid}")]),
      (CreateAccess,"ثبت دسترسی",false,[("post","/Identity/RoleAccess"),("get","/Identity/Menu/MenuBindTreeMenu"),("get","/Identity/MenuApi/BindByMenu/{MenuGUID}")]),
      (Users,"کاربران",true,[("post","/Identity/User/BindPaging"),("put","/Identity/User/UserBlockUser"),("put","/Identity/User/UserLockUser"),("delete","/Identity/User/{Guid}")]),
      (CreateUser,"ثبت کاربر",false,[("post","/Identity/User")]),
      (EditUser,"ویرایش کاربر",false,[("get","/Identity/User/{Guid}"),("put","/Identity/User")]),
      (UserRoles,"نقش‌های کاربر",false,[("post","/Identity/UserRole/BindPaging"),("delete","/Identity/UserRole/{Guid}")]),
      (CreateUserRole,"انتساب نقش",false,[("post","/Identity/UserRole"),("get","/Identity/Role/RoleFindAllTree"),("post","/Identity/OrgLocation/SimpleBindPaging")]),
      (EditUserRole,"ویرایش انتساب",false,[("get","/Identity/UserRole/{Guid}"),("put","/Identity/UserRole"),("get","/Identity/Role/RoleFindAllTree"),("post","/Identity/OrgLocation/SimpleBindPaging")]),
      (Invites,"دعوت کاربران",true,[("post","/Identity/UserInvite/BindPaging"),("delete","/Identity/UserInvite/{Guid}")]),
      (CreateInvite,"ثبت دعوت",false,[("post","/Identity/UserInvite")]),
      (Menus,"منوها",true,[("post","/Identity/Menu/BindPaging")]),
      (Apis,"APIها",true,[("post","/Identity/Api/BindPaging")]),
      (MenuApis,"ارتباط منو و API",true,[("post","/Identity/MenuApi/BindPaging")]),
      (Subsystems,"زیرسیستم‌ها",true,[("post","/Identity/SubSystem/BindPaging")]),
      (Organizations,"مرکز و سازمان",true,[("post","/Identity/OrgLocation/BindPaging")]),
      (OrganizationTypes,"انواع سازمان",true,[("post","/Identity/OrgLocationType/BindPaging")]),
      (EditOrganization,"ویرایش مشخصات مرکز",false,[("get","/Identity/OrgLocation/{Guid}"),("put","/Identity/OrgLocation")])
    ];
    internal static async Task ApplyAsync(ApplicationDbContext db,Guid role,Guid subsystem,CancellationToken ct)
    {
        var root=await db.Menu.SingleOrDefaultAsync(m=>m.routerLink==Root,ct);
        if(root==null)
        {
            root=new Menu{routerLink=Root,label="مدیریت کاربران و دسترسی‌ها",icon="pi pi-shield",ShowInMenu=true,IsPublic=false,ConvertID="HEMO-R06-IAM:root"};
            db.Menu.Add(root);await db.SaveChangesAsync(ct);
        }
        else if(root.IsPublic||!root.ShowInMenu||root.ConvertID!="HEMO-R06-IAM:root")throw new InvalidOperationException("Admin root conflict.");
        // Separate the metadata/organization groups from the user-management group.
        async Task<Menu> Section(string path,string label,string icon)
        {
            var key="HEMO-R06-IAM:section:"+path;
            var section=await db.Menu.SingleOrDefaultAsync(m=>m.routerLink==path,ct);
            if(section==null)
            {
                section=new Menu{routerLink=path,label=label,icon=icon,ShowInMenu=true,IsPublic=false,ConvertID=key};
                db.Menu.Add(section);await db.SaveChangesAsync(ct);
            }
            else if(section.IsPublic||!section.ShowInMenu||section.ConvertID!=key)
                throw new InvalidOperationException("Admin section conflict: "+path);
            return section;
        }
        var settings=await Section("/hemo/admin/settings","تنظیمات سیستم","pi pi-cog");
        var organization=await Section("/hemo/admin/organization","ساختار سازمانی","pi pi-building");
        foreach(var p in Pages)
        {
            var parent=p.Path.StartsWith(SystemSettings+"/",StringComparison.Ordinal)?settings:
                       p.Path.StartsWith(Organization+"/",StringComparison.Ordinal)?organization:root;
            var menu=await db.Menu.SingleOrDefaultAsync(m=>m.routerLink==p.Path,ct);
            if(menu==null)
            {
                menu=new Menu{routerLink=p.Path,label=p.Label,icon="pi pi-users",ShowInMenu=p.Visible,IsPublic=false,PMenuGUID=parent.GUID,ConvertID="HEMO-R06-IAM:"+p.Path};
                db.Menu.Add(menu);await db.SaveChangesAsync(ct);
            }
            else if(menu.IsPublic||menu.ShowInMenu!=p.Visible)throw new InvalidOperationException("IAM menu visibility conflict: "+p.Path);
            foreach(var e in p.Apis)
            {
                var api=await db.Api.SingleOrDefaultAsync(a=>a.SubSystemGUID==subsystem&&a.APITypeName.ToLower()==e.Method&&a.DownstreamPathTemplate.ToLower()==e.Api.ToLower(),ct);
                if(api==null)
                {
                    api=new Api{SubSystemGUID=subsystem,APITypeName=e.Method,DownstreamPathTemplate=e.Api,UpstreamPathTemplate=e.Api,Title=p.Label+" "+e.Method,Active=true,IsPublic=false};
                    db.Api.Add(api);await db.SaveChangesAsync(ct);
                }
                else if(!api.Active||api.IsPublic)throw new InvalidOperationException("IAM endpoint conflict: "+e.Api);
                if(!await db.MenuApi.AnyAsync(x=>x.MenuGUID==menu.GUID&&x.ApiGUID==api.GUID,ct))
                {db.MenuApi.Add(new MenuApi{MenuGUID=menu.GUID,ApiGUID=api.GUID});await db.SaveChangesAsync(ct);}
                if(!await db.RoleAccess.AnyAsync(x=>x.MenuGUID==menu.GUID&&x.RoleGUID==role&&x.ApiGUID==api.GUID,ct))
                {db.RoleAccess.Add(new RoleAccess{MenuGUID=menu.GUID,RoleGUID=role,ApiGUID=api.GUID});await db.SaveChangesAsync(ct);}
            }
        }
    }
}
