using System.Reflection;
using Application.Common.Interfaces;
using Application.Common.Utility.Security;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Data;

public class ApplicationDbContext : DbContext, IApplicationDbContext
{
    private IApplicationDbContext _applicationDbContextImplementation;
    private AuthService AuthService;

    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options, AuthService AuthService) : base(options)
    {
        this.AuthService = AuthService;
    }
    public  DbSet<BlockListIP> BlockListIP { get; set;}
    public DbSet<DemoRequest> DemoRequest { get; set; }
    public DbSet<Department> Department { get; set; }
    public DbSet<Discount> Discount { get; set; }
    public DbSet<SystemSetting> SystemSetting { get; set; }
    public DbSet<Ticket> Ticket { get; set; }
    public DbSet<TicketMessage> TicketMessage { get; set; }
    public DbSet<TicketStatus> TicketStatus { get; set; }
    public DbSet<Api> Api { get; set; }
    public DbSet<Menu> Menu { get; set; }
    public DbSet<OrgLocation> OrgLocation { get; set; }
    public DbSet<OrglocationPackage> OrglocationPackage { get; set; }
    public DbSet<OrgLocationType> OrgLocationType { get; set; }
    public DbSet<OrgType> OrgType { get; set; }
    public DbSet<OTP> OTP { get; set; }
    public DbSet<Package> Package { get; set; }
    public DbSet<PackageCategory> PackageCategory { get; set; }
    public DbSet<PasswordBlockList> PasswordBlockList { get; set; }
    public DbSet<Priority> Priority { get; set; }
    public DbSet<Role> Role { get; set; }
    public DbSet<ShoppingCartStatus> ShoppingCartStatus { get; set; }
    public DbSet<sso> sso { get; set; }
    public DbSet<SubSystem> SubSystem { get; set; }
    public DbSet<User> User { get; set; }
    public DbSet<UserRole> UserRole { get; set; }
    public DbSet<Whitelisting> Whitelisting { get; set; }

    public DbSet<UserInvite> UserInvite { get; set; }
    public DbSet<RoleAccess> RoleAccess { get; set; }
    public DbSet<ShoppingCart> ShoppingCart { get; set; }
    public DbSet<ShoppingCartProduct> ShoppingCartProduct { get; set; }
    public DbSet<MenuApi> MenuApi { get; set; }

    public DbSet<HemoAdmissionAlert> HemoAdmissionAlert { get; set; }
    public DbSet<HemoAdmissionType> HemoAdmissionType { get; set; }
    public DbSet<HemoInsurance> HemoInsurance { get; set; }
    public DbSet<HemoSupplySource> HemoSupplySource { get; set; }
    public DbSet<HemoWard> HemoWard { get; set; }
    public DbSet<HemoRoom> HemoRoom { get; set; }
    public DbSet<HemoBed> HemoBed { get; set; }
    public DbSet<HemoPhysicianProfile> HemoPhysicianProfile { get; set; }
    public DbSet<Patient> Patient { get; set; }
    public DbSet<PatientAdmission> PatientAdmission { get; set; }
    public DbSet<PatientAdmissionLocationEvent> PatientAdmissionLocationEvent { get; set; }
    public DbSet<PatientAdmissionReview> PatientAdmissionReview { get; set; }

    public DbSet<BloodRequest> BloodRequest { get; set; }
    public DbSet<BloodRequestItem> BloodRequestItem { get; set; }
    public DbSet<RequestClinicalData> RequestClinicalData { get; set; }
    public DbSet<RequestApproval> RequestApproval { get; set; }

    public DbSet<BankBloodUnit> BankBloodUnit { get; set; }
    public DbSet<BankCompatibilityTest> BankCompatibilityTest { get; set; }
    public DbSet<BankUnitEvent> BankUnitEvent { get; set; }
    public DbSet<BankTemperatureLog> BankTemperatureLog { get; set; }

    public DbSet<BloodTransfer> BloodTransfer { get; set; }
    public DbSet<BloodTransferEvent> BloodTransferEvent { get; set; }
    public DbSet<BloodTransferVital> BloodTransferVital { get; set; }

    public DbSet<HemoReaction> HemoReaction { get; set; }
    public DbSet<HemoReactionEvent> HemoReactionEvent { get; set; }
    public DbSet<HemoCapa> HemoCapa { get; set; }
    public DbSet<HemoReport> HemoReport { get; set; }

    public DbSet<HemoEquipment> HemoEquipment { get; set; }
    public DbSet<HemoEquipmentEvent> HemoEquipmentEvent { get; set; }
    public DbSet<HemoEquipmentIncident> HemoEquipmentIncident { get; set; }
    public DbSet<HemoQualityRecord> HemoQualityRecord { get; set; }
    public DbSet<HemoQualityLine> HemoQualityLine { get; set; }
    public DbSet<HemoQualityEvent> HemoQualityEvent { get; set; }
    public DbSet<HemoFacilityProfile> HemoFacilityProfile { get; set; }
    public DbSet<HemoFacilityProfileEvent> HemoFacilityProfileEvent { get; set; }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());
        foreach (var entityType in builder.Model.GetEntityTypes())
        {
            foreach (var foreignKey in entityType.GetForeignKeys())
            {
                foreignKey.DeleteBehavior = DeleteBehavior.Restrict;
            }
        }
    }
}