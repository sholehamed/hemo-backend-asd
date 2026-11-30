using Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Data;

// Only called by the existing opt-in HEMO Development seed, inside its transaction.
// Never alter existing clinical grants, passwords, admission rows or existing profile values.
public static class HemoMasterDataDemoSeed
{
    public const string Path="/hemo/master-data/physicians";
    public const string LookupMenuPath="/hemo/master-data/lookup";
    private const string Prefix="HEMO-DEMO-ST02:",Marker="HEMO-R05-MASTER:";
    public static readonly HemoDemoSeed.Account Manager=new("MasterDataManager","hemo.masterdata.manager","HEMO | مدیر اطلاعات پایه","مدیر اطلاعات پایه",[]);
    public static readonly (string Key,string Method,string Path)[] Endpoints=[
        ("capabilities","get","/Identity/HemoMasterData/Capabilities"),
        ("list","post","/Identity/HemoMasterData/PhysicianList"),
        ("candidates","post","/Identity/HemoMasterData/PhysicianCandidates"),
        ("lookup","post","/Identity/HemoMasterData/PhysicianLookup"),
        ("create","post","/Identity/HemoMasterData/PhysicianCreate"),
        ("edit","post","/Identity/HemoMasterData/PhysicianEdit")
    ];
    internal static async Task ApplyAsync(ApplicationDbContext db,Guid org,Guid subsystem,CancellationToken ct)
    {
        var root=await db.Menu.SingleOrDefaultAsync(m=>m.routerLink=="/Hemo",ct);
        if(root==null)
        {
            root=new Menu{routerLink="/Hemo",label="هموویژیلانس",icon="pi pi-heart",ShowInMenu=true,IsPublic=false,ConvertID="HEMO-R02-COMPANY-MENU"};
            db.Menu.Add(root);await db.SaveChangesAsync(ct);
        }
        else if(root.ConvertID!="HEMO-R02-COMPANY-MENU"||root.PMenuGUID!=null||root.IsPublic||!root.ShowInMenu)
            throw new InvalidOperationException("Existing HEMO root is not owned by demo seed.");
        async Task<Menu> MenuFor(string path,string label,bool visible)
        {
            var m=await db.Menu.SingleOrDefaultAsync(x=>x.routerLink==path,ct);
            if(m==null)
            {
                m=new Menu{routerLink=path,label=label,icon="pi pi-database",PMenuGUID=root.GUID,ShowInMenu=visible,IsPublic=false,ConvertID=Marker+path};
                db.Menu.Add(m);await db.SaveChangesAsync(ct);
            }
            else if(m.ConvertID!=Marker+path||m.PMenuGUID!=root.GUID||m.IsPublic||m.ShowInMenu!=visible)
                throw new InvalidOperationException("Existing master data menu conflicts with demo seed: "+path);
            return m;
        }
        var admin=await MenuFor(Path,"مدیریت پزشکان",true);
        var lookup=await MenuFor(LookupMenuPath,"انتخاب پزشک (داخلی)",false);
        var apiIds=new Dictionary<string,Guid>();
        foreach(var e in Endpoints)
        {
            var api=await db.Api.SingleOrDefaultAsync(x=>x.SubSystemGUID==subsystem&&x.APITypeName==e.Method&&x.DownstreamPathTemplate==e.Path,ct);
            if(api==null)
            {
                api=new Api{SubSystemGUID=subsystem,APITypeName=e.Method,DownstreamPathTemplate=e.Path,UpstreamPathTemplate=e.Path,Title="HEMO R05 "+e.Key,Active=true,IsPublic=false,ConvertID=Marker+e.Key};
                db.Api.Add(api);await db.SaveChangesAsync(ct);
            }
            else if(!api.Active||api.IsPublic||api.UpstreamPathTemplate!=e.Path)
                throw new InvalidOperationException("Master data API has incompatible metadata: "+e.Path);
            apiIds[e.Key]=api.GUID;
        }
        var manager=await db.Role.SingleAsync(x=>x.ConvertID==Prefix+Manager.Key&&x.OrgLocationGUID==org,ct);
        var admissionRoles=await db.Role.Where(x=>x.OrgLocationGUID==org&&(x.ConvertID==Prefix+"Admission"||x.ConvertID==Prefix+"Supervisor")).Select(x=>x.GUID).ToListAsync(ct);
        async Task Map(Menu m,IEnumerable<Guid> allowed,IEnumerable<Guid> roleIds)
        {
            var ids=allowed.ToArray();var roles=roleIds.ToArray();
            if(await db.MenuApi.AnyAsync(x=>x.MenuGUID==m.GUID&&!ids.Contains(x.ApiGUID),ct)||
               await db.RoleAccess.AnyAsync(x=>x.MenuGUID==m.GUID&&(!x.ApiGUID.HasValue||!ids.Contains(x.ApiGUID.Value)||!roles.Contains(x.RoleGUID)),ct))
                throw new InvalidOperationException("Unexpected grant on demo master data menu.");
            foreach(var id in ids)
            {
                if(!await db.MenuApi.AnyAsync(x=>x.MenuGUID==m.GUID&&x.ApiGUID==id,ct))
                {db.MenuApi.Add(new MenuApi{MenuGUID=m.GUID,ApiGUID=id});await db.SaveChangesAsync(ct);}
                foreach(var role in roles)
                    if(!await db.RoleAccess.AnyAsync(x=>x.RoleGUID==role&&x.MenuGUID==m.GUID&&x.ApiGUID==id,ct))
                    {db.RoleAccess.Add(new RoleAccess{RoleGUID=role,MenuGUID=m.GUID,ApiGUID=id});await db.SaveChangesAsync(ct);}
            }
        }
        await Map(admin,apiIds.Values,new[]{manager.GUID});
        await Map(lookup,new[]{apiIds["capabilities"],apiIds["lookup"]},admissionRoles);
        var doctor=await db.User.SingleAsync(x=>x.ConvertID==Prefix+"Doctor",ct);
        if(!await db.HemoPhysicianProfile.IgnoreQueryFilters().AnyAsync(x=>x.OrgLocationGUID==org&&x.UserGUID==doctor.GUID,ct))
        {
            if(await db.HemoPhysicianProfile.IgnoreQueryFilters().AnyAsync(x=>x.OrgLocationGUID==org&&x.MedicalCouncilNumber=="DEMO-R05-DOCTOR",ct))
                throw new InvalidOperationException("Demo physician reference already belongs to another account.");
            db.HemoPhysicianProfile.Add(new HemoPhysicianProfile{OrgLocationGUID=org,UserGUID=doctor.GUID,MedicalCouncilNumber="DEMO-R05-DOCTOR",Specialty="نمونه آموزشی؛ فاقد اعتبار حرفه‌ای",Active=true,ConvertID=Marker+"Doctor"});
            await db.SaveChangesAsync(ct);
        }
    }
}
