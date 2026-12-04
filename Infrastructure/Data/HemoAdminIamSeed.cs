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
    public static readonly (string Path,string Label,bool Visible,(string Method,string Api)[] Apis)[] Pages=[
      (Roles,"نقش‌ها",true,[("post","/Identity/Role/BindPaging"),("get","/Identity/Role/RoleFindAllTree"),("delete","/Identity/Role/{Guid}"),("put","/Identity/RoleAccess/CopyRoleAccess")]),
      (CreateRole,"ثبت نقش",false,[("post","/Identity/Role")]),
      (EditRole,"ویرایش نقش",false,[("get","/Identity/Role/{Guid}"),("put","/Identity/Role")]),
      (Access,"دسترسی‌های نقش",false,[("post","/Identity/RoleAccess/BindPaging"),("delete","/Identity/RoleAccess/{Guid}")]),
      (CreateAccess,"ثبت دسترسی",false,[("post","/Identity/RoleAccess"),("get","/Identity/Menu/MenuBindTreeMenu"),("get","/Identity/MenuApi/BindByMenu/{MenuGUID}")])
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
        foreach(var p in Pages)
        {
            var menu=await db.Menu.SingleOrDefaultAsync(m=>m.routerLink==p.Path,ct);
            if(menu==null)
            {
                menu=new Menu{routerLink=p.Path,label=p.Label,icon="pi pi-users",ShowInMenu=p.Visible,IsPublic=false,PMenuGUID=root.GUID,ConvertID="HEMO-R06-IAM:"+p.Path};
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
