using Application.Common.Models;
using Application.Common.Exceptions;
using Application.Common.Utility.Security;
namespace Application.Core.PatientAdmission_core;

// This is an append-only record of documented admission location, not proof of physical transfer.
internal record AdmissionLocationSnapshot(Guid? BedGuid,string Ward,string? RoomName,string BedNumber)
{
    internal static AdmissionLocationSnapshot Capture(PatientAdmission a)=>new(a.BedGUID,a.Ward,a.RoomName,a.BedNumber);
    internal static void Record(IApplicationDbContext db,PatientAdmission a,UserRoleInfo actor,AdmissionLocationSnapshot? previous)
    {
        var current=Capture(a);
        if(previous==current)return;
        db.PatientAdmissionLocationEvent.Add(new PatientAdmissionLocationEvent{
            PatientAdmissionGUID=a.GUID,Action=previous==null?"Initial":"Changed",
            PreviousBedGUID=previous?.BedGuid,PreviousWard=previous?.Ward,PreviousRoomName=previous?.RoomName,PreviousBedNumber=previous?.BedNumber,
            BedGUID=current.BedGuid,Ward=current.Ward,RoomName=current.RoomName,BedNumber=current.BedNumber,
            ActorUserGUID=actor.UserGuid,ActorRoleGUID=actor.RoleGuid,OccurredAt=DateTime.UtcNow
        });
    }
}
public record AdmissionLocationEventView(Guid Guid,string Action,Guid? PreviousBedGuid,string? PreviousWard,string? PreviousRoomName,string? PreviousBedNumber,Guid? BedGuid,string Ward,string? RoomName,string BedNumber,Guid ActorUserGuid,Guid ActorRoleGuid,DateTime OccurredAt);
public record AdmissionLocationHistoryQuery(Guid Guid,int PageNumber=1,int PageSize=20):IRequest<PaginatedList<AdmissionLocationEventView>>;
public class AdmissionLocationHistoryHandler(UserRoleService roles,AuthService auth):IRequestHandler<AdmissionLocationHistoryQuery,PaginatedList<AdmissionLocationEventView>>
{
    public async Task<PaginatedList<AdmissionLocationEventView>> Handle(AdmissionLocationHistoryQuery r,CancellationToken ct)
    {
        var actor=await AdmissionScope.GetAsync(roles,auth,"get","/Identity/PatientAdmission/{guid}/LocationHistory",ct);
        // Existing admission-detail authorization is also required, so a new grant cannot expose a patient by itself.
        if(!await AdmissionScope.HasAccessAsync(roles,actor,"get","/Identity/PatientAdmission/{guid}",ct))throw new ForbiddenAccessException();
        var db=roles.db;
        if(!await db.PatientAdmission.AsNoTracking().AnyAsync(a=>a.GUID==r.Guid&&a.OrgLocationGUID==actor.OrgLocationGUID&&!a.Patient.IsDelete,ct))
            throw new ServiceExeption("پرونده در محدوده مجاز یافت نشد.");
        var q=db.PatientAdmissionLocationEvent.AsNoTracking().Where(e=>e.PatientAdmissionGUID==r.Guid&&e.PatientAdmission.OrgLocationGUID==actor.OrgLocationGUID&&!e.PatientAdmission.Patient.IsDelete);
        var page=Math.Clamp(r.PageNumber,1,100000);var size=Math.Clamp(r.PageSize,1,100);
        var count=await q.CountAsync(ct);
        var data=await q.OrderByDescending(e=>e.OccurredAt).ThenBy(e=>e.GUID).Skip((page-1)*size).Take(size)
            .Select(e=>new AdmissionLocationEventView(e.GUID,e.Action,e.PreviousBedGUID,e.PreviousWard,e.PreviousRoomName,e.PreviousBedNumber,e.BedGUID,e.Ward,e.RoomName,e.BedNumber,e.ActorUserGUID,e.ActorRoleGUID,e.OccurredAt)).ToListAsync(ct);
        return new PaginatedList<AdmissionLocationEventView>(data,count,page,size);
    }
}
