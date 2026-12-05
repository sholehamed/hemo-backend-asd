using Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Data;

// Only called by the existing opt-in HEMO Development seed, inside its transaction.
// Never alter existing clinical grants, passwords, admission rows or existing profile values.
public static class HemoMasterDataDemoSeed
{
    public const string Path="/hemo/master-data/physicians";
    public const string LookupMenuPath="/hemo/master-data/lookup";
    public const string CarePath="/hemo/master-data/care-locations";
    public const string CareLookupPath="/hemo/master-data/care-lookup";
    public const string LocationHistoryPath="/hemo/master-data/location-history";
    public const string ReferencePath="/hemo/master-data/references";
    public const string InsuranceLookupPath="/hemo/master-data/insurance-lookup";
    public const string BankReferenceLookupPath="/hemo/master-data/bank-reference-lookup";
    private const string Prefix="HEMO-DEMO-ST02:",Marker="HEMO-R05-MASTER:";
    public static readonly HemoDemoSeed.Account Manager=new("MasterDataManager","hemo.masterdata.manager","HEMO | مدیر اطلاعات پایه","مدیر اطلاعات پایه",[]);
    public static readonly HemoDemoSeed.Account Admin=new("Admin","hemo.admin","Admin","مدیر سامانه",[]);
    public static readonly (string Key,string Method,string Path)[] Endpoints=[
        ("capabilities","get","/Identity/HemoMasterData/Capabilities"),
        ("list","post","/Identity/HemoMasterData/PhysicianList"),
        ("candidates","post","/Identity/HemoMasterData/PhysicianCandidates"),
        ("lookup","post","/Identity/HemoMasterData/PhysicianLookup"),
        ("create","post","/Identity/HemoMasterData/PhysicianCreate"),
        ("edit","post","/Identity/HemoMasterData/PhysicianEdit")
    ];
    public static readonly (string Key,string Method,string Path)[] CareEndpoints=[
        ("care-list","post","/Identity/HemoMasterData/CareLocationList"),
        ("care-create","post","/Identity/HemoMasterData/CareLocationCreate"),
        ("care-edit","post","/Identity/HemoMasterData/CareLocationEdit"),
        ("care-lookup","post","/Identity/HemoMasterData/CareBedLookup"),
        ("location-history","get","/Identity/PatientAdmission/{guid:guid}/LocationHistory")
    ];
    public static readonly (string Key,string Method,string Path)[] ReferenceEndpoints=[
        ("reference-list","post","/Identity/HemoMasterData/ReferenceCatalogList"),
        ("reference-create","post","/Identity/HemoMasterData/ReferenceCatalogCreate"),
        ("reference-edit","post","/Identity/HemoMasterData/ReferenceCatalogEdit"),
        ("insurance-lookup","post","/Identity/HemoMasterData/InsuranceLookup"),
        ("admission-type-lookup","post","/Identity/HemoMasterData/AdmissionTypeLookup"),
        ("admission-alert-lookup","post","/Identity/HemoMasterData/AdmissionAlertLookup"),
        ("supply-lookup","post","/Identity/HemoMasterData/SupplySourceLookup"),
        ("equipment-lookup","post","/Identity/HemoMasterData/BankEquipmentLookup")
    ];
    internal static async Task ApplyAsync(ApplicationDbContext db,Guid org,Guid subsystem,CancellationToken ct,bool includeCareLocations=false,bool includeReferences=false,bool includeBank=false,bool includeAdmin=false)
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
        foreach(var e in Endpoints.Concat(includeCareLocations?CareEndpoints:Array.Empty<(string Key,string Method,string Path)>()).Concat(includeReferences?ReferenceEndpoints:Array.Empty<(string Key,string Method,string Path)>()))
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
        var ownerKey=includeAdmin?Admin.Key:Manager.Key;
        var manager=await db.Role.SingleAsync(x=>x.ConvertID==Prefix+ownerKey&&x.OrgLocationGUID==org,ct);
        if(manager.Gkey<=2)throw new InvalidOperationException("HEMO master data owner cannot be a reserved role.");
        var legacy=includeAdmin?await db.Role.SingleOrDefaultAsync(x=>x.ConvertID==Prefix+Manager.Key&&x.OrgLocationGUID==org,ct):null;
        var admissionRoles=await db.Role.Where(x=>x.OrgLocationGUID==org&&(x.ConvertID==Prefix+"Admission"||x.ConvertID==Prefix+"Supervisor")).Select(x=>x.GUID).ToListAsync(ct);
        async Task Map(Menu m,IEnumerable<Guid> allowed,IEnumerable<Guid> roleIds)
        {
            var ids=allowed.ToArray();var roles=roleIds.ToArray();
            // Transfer only the original seed-owned management grants, not clinical lookup or custom/delegated grants.
            if(legacy!=null&&m.ShowInMenu&&roles.Length==1&&roles[0]==manager.GUID)
            {
                var old=await db.RoleAccess.Where(x=>x.MenuGUID==m.GUID&&x.RoleGUID==legacy.GUID).ToListAsync(ct);
                foreach(var grant in old)
                {
                    if(!grant.ApiGUID.HasValue||!ids.Contains(grant.ApiGUID.Value)||grant.PRoleAccessGUID.HasValue||grant.OrglocationPackageGUID.HasValue||
                       await db.RoleAccess.AnyAsync(x=>x.PRoleAccessGUID==grant.GUID,ct)||
                       await db.RoleAccess.AnyAsync(x=>x.RoleGUID==manager.GUID&&x.MenuGUID==m.GUID&&x.ApiGUID==grant.ApiGUID,ct))
                        throw new InvalidOperationException("Existing master data access needs manual review before transfer.");
                    grant.RoleGUID=manager.GUID;
                    await db.SaveChangesAsync(ct);
                }
            }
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
        await Map(admin,Endpoints.Select(e=>apiIds[e.Key]),new[]{manager.GUID});
        await Map(lookup,new[]{apiIds["capabilities"],apiIds["lookup"]},admissionRoles);
        if(includeCareLocations)
        {
            var care=await MenuFor(CarePath,"مدیریت بخش، اتاق و تخت",true);
            var careLookup=await MenuFor(CareLookupPath,"انتخاب محل بستری (داخلی)",false);
            var history=await MenuFor(LocationHistoryPath,"تاریخچه محل بستری (داخلی)",false);
            await Map(care,new[]{apiIds["capabilities"],apiIds["care-list"],apiIds["care-create"],apiIds["care-edit"]},new[]{manager.GUID});
            await Map(careLookup,new[]{apiIds["care-lookup"]},admissionRoles);
            var viewer=await db.Role.Where(x=>x.OrgLocationGUID==org&&x.ConvertID==Prefix+"Viewer").Select(x=>x.GUID).ToListAsync(ct);
            await Map(history,new[]{apiIds["location-history"]},admissionRoles.Concat(viewer));
            // Do not match on labels: a renamed or disabled seed-owned location must stay as edited.
            var ward=await db.HemoWard.IgnoreQueryFilters().SingleOrDefaultAsync(x=>x.OrgLocationGUID==org&&x.ConvertID==Marker+"Ward",ct);
            if(ward==null)
            {
                if(await db.HemoWard.IgnoreQueryFilters().AnyAsync(x=>x.OrgLocationGUID==org&&x.Name=="بخش آموزشی R05",ct))
                    throw new InvalidOperationException("Demo ward label conflicts with an existing ward.");
                ward=new HemoWard{OrgLocationGUID=org,Name="بخش آموزشی R05",Code="DEMO01",ConvertID=Marker+"Ward"};
                db.HemoWard.Add(ward);await db.SaveChangesAsync(ct);
            }
            if(!ward.IsDelete)
            {
                var room=await db.HemoRoom.IgnoreQueryFilters().SingleOrDefaultAsync(x=>x.OrgLocationGUID==org&&x.ConvertID==Marker+"Room",ct);
                if(room==null)
                {
                    if(await db.HemoRoom.IgnoreQueryFilters().AnyAsync(x=>x.OrgLocationGUID==org&&x.WardGUID==ward.GUID&&x.Name=="اتاق آموزشی ۱",ct))
                        throw new InvalidOperationException("Demo room label conflicts with an existing room.");
                    room=new HemoRoom{OrgLocationGUID=org,WardGUID=ward.GUID,Name="اتاق آموزشی ۱",ConvertID=Marker+"Room"};
                    db.HemoRoom.Add(room);await db.SaveChangesAsync(ct);
                }
                else if(room.WardGUID!=ward.GUID)throw new InvalidOperationException("Demo room parent mismatch.");
                if(!room.IsDelete)
                    foreach(var number in new[]{"R05-B01","R05-B02"})
                    {
                        var bed=await db.HemoBed.IgnoreQueryFilters().SingleOrDefaultAsync(x=>x.OrgLocationGUID==org&&x.ConvertID==Marker+number,ct);
                        if(bed==null)
                        {
                            if(await db.HemoBed.IgnoreQueryFilters().AnyAsync(x=>x.OrgLocationGUID==org&&x.RoomGUID==room.GUID&&x.Number==number,ct))
                                throw new InvalidOperationException("Demo bed number conflicts with an existing bed.");
                            db.HemoBed.Add(new HemoBed{OrgLocationGUID=org,RoomGUID=room.GUID,Number=number,ConvertID=Marker+number});
                            await db.SaveChangesAsync(ct);
                        }
                        else if(bed.RoomGUID!=room.GUID)throw new InvalidOperationException("Demo bed parent mismatch.");
                    }
            }
        }
        if(includeReferences)
        {
            var reference=await MenuFor(ReferencePath,"مدیریت بیمه و منابع تأمین",true);
            var insuranceLookup=await MenuFor(InsuranceLookupPath,"انتخاب بیمه (داخلی)",false);
            await Map(reference,new[]{apiIds["capabilities"],apiIds["reference-list"],apiIds["reference-create"],apiIds["reference-edit"]},new[]{manager.GUID});
            await Map(insuranceLookup,new[]{apiIds["insurance-lookup"],apiIds["admission-type-lookup"],apiIds["admission-alert-lookup"]},admissionRoles);
            if(includeBank)
            {
                var bankLookup=await MenuFor(BankReferenceLookupPath,"انتخاب اطلاعات بانک خون (داخلی)",false);
                var bankRoles=await db.Role.Where(x=>x.OrgLocationGUID==org&&(x.ConvertID==Prefix+"BloodBank"||x.ConvertID==Prefix+"BankSupervisor")).Select(x=>x.GUID).ToListAsync(ct);
                await Map(bankLookup,new[]{apiIds["supply-lookup"],apiIds["equipment-lookup"]},bankRoles);
            }
            foreach(var (category,name) in new[]{("Allergy","سابقه آلرژی"),("Alloantibody","سابقه آنتی‌بادی"),("Leukoreduced","نیاز به کم‌لوکوسیت"),("Irradiated","نیاز به فرآورده اشعه‌دیده")})
            {
                if(!await db.HemoAdmissionAlert.IgnoreQueryFilters().AnyAsync(x=>x.OrgLocationGUID==org&&x.Category==category,ct))
                {
                    db.HemoAdmissionAlert.Add(new HemoAdmissionAlert{OrgLocationGUID=org,Name=name,Category=category,ConvertID="HEMO-R07-ALERT:"+category});
                    await db.SaveChangesAsync(ct);
                }
            }
            foreach(var (category,name) in new[]{("Inpatient","بستری"),("Emergency","اورژانس"),("Outpatient","سرپایی")})
            {
                var marker="HEMO-R07-ADMISSION-TYPE:"+category;
                if(!await db.HemoAdmissionType.IgnoreQueryFilters().AnyAsync(x=>x.OrgLocationGUID==org&&x.ConvertID==marker,ct))
                {
                    if(await db.HemoAdmissionType.IgnoreQueryFilters().AnyAsync(x=>x.OrgLocationGUID==org&&x.Name==name,ct))
                        throw new InvalidOperationException("Admission type seed conflicts with existing reference.");
                    db.HemoAdmissionType.Add(new HemoAdmissionType{OrgLocationGUID=org,Name=name,Category=category,ConvertID=marker});await db.SaveChangesAsync(ct);
                }
            }
            if(!await db.HemoInsurance.IgnoreQueryFilters().AnyAsync(x=>x.OrgLocationGUID==org&&x.ConvertID==Marker+"Insurance",ct))
            {
                if(await db.HemoInsurance.IgnoreQueryFilters().AnyAsync(x=>x.OrgLocationGUID==org&&x.Name=="بیمه آموزشی R05",ct))
                    throw new InvalidOperationException("Demo insurance label conflicts with an existing reference.");
                db.HemoInsurance.Add(new HemoInsurance{OrgLocationGUID=org,Name="بیمه آموزشی R05",ConvertID=Marker+"Insurance"});
                await db.SaveChangesAsync(ct);
            }
            if(!await db.HemoSupplySource.IgnoreQueryFilters().AnyAsync(x=>x.OrgLocationGUID==org&&x.ConvertID==Marker+"SupplySource",ct))
            {
                if(await db.HemoSupplySource.IgnoreQueryFilters().AnyAsync(x=>x.OrgLocationGUID==org&&x.Name=="منبع تأمین آموزشی R05",ct))
                    throw new InvalidOperationException("Demo supply label conflicts with an existing reference.");
                db.HemoSupplySource.Add(new HemoSupplySource{OrgLocationGUID=org,Name="منبع تأمین آموزشی R05",ConvertID=Marker+"SupplySource"});
                await db.SaveChangesAsync(ct);
            }
        }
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
