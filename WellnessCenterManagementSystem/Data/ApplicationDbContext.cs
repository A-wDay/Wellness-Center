using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using WellnessCenterManagementSystem.Models;

namespace WellnessCenterManagementSystem.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(
        DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<ServiceOffering> ServiceOfferings => Set<ServiceOffering>();
    public DbSet<Member> Members => Set<Member>();
    public DbSet<Membership> Memberships => Set<Membership>();
    public DbSet<Appointment> Appointments => Set<Appointment>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<Facility> Facilities => Set<Facility>();
    public DbSet<ClassOrEvent> ClassOrEvents => Set<ClassOrEvent>();
    public DbSet<MembershipSubscription> MembershipSubscriptions => Set<MembershipSubscription>();
    public DbSet<PaymentTransaction> PaymentTransactions => Set<PaymentTransaction>();

    public DbSet<ClientRecord> ClientRecords => Set<ClientRecord>();
    public DbSet<ClientAssignment> ClientAssignments => Set<ClientAssignment>();
    public DbSet<ChildRegistration> ChildRegistrations => Set<ChildRegistration>();
    public DbSet<AuthorizedPickupPerson> AuthorizedPickupPersons => Set<AuthorizedPickupPerson>();
    public DbSet<ChildAttendanceRecord> ChildAttendanceRecords => Set<ChildAttendanceRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<ClientAssignment>(a =>
        {
            a.HasKey(x => new { x.SpecialistId, x.MemberId });
            a.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.SpecialistId);
            a.HasOne(x => x.Member).WithMany().HasForeignKey(x => x.MemberId);
        });
        modelBuilder.Entity<ClientRecord>(r =>
        {
            r.HasOne<Member>().WithMany().HasForeignKey(x => x.MemberId).OnDelete(DeleteBehavior.Restrict);
            r.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.SpecialistId).OnDelete(DeleteBehavior.Restrict);
            r.Property(x => x.Version).IsConcurrencyToken();
            r.HasIndex(x => new { x.MemberId, x.CreatedUtc });
        });
        modelBuilder.Entity<ChildRegistration>(entity =>
        {
            entity.Property(x => x.FullName).IsRequired().HasMaxLength(100);
            entity.Property(x => x.GuardianName).IsRequired().HasMaxLength(100);
            entity.Property(x => x.GuardianPhone).IsRequired().HasMaxLength(30);
            entity.HasIndex(x => x.FullName);
            entity.HasOne(x => x.GuardianMember).WithMany()
                .HasForeignKey(x => x.GuardianMemberId).OnDelete(DeleteBehavior.Restrict);
            entity.Property(x => x.GuardianMemberId).IsConcurrencyToken();
            entity.HasIndex(x => new { x.GuardianMemberId, x.DateOfBirth, x.NameKey })
                .IsUnique().HasFilter("\"GuardianMemberId\" IS NOT NULL");
        });
        modelBuilder.Entity<AuthorizedPickupPerson>(entity =>
        {
            entity.Property(x => x.Name).IsRequired().HasMaxLength(100);
            entity.HasOne(x => x.ChildRegistration)
                .WithMany(x => x.AuthorizedPickupPersons)
                .HasForeignKey(x => x.ChildRegistrationId)
                .OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<ChildAttendanceRecord>(entity =>
        {
            entity.Property(x => x.PickedUpByName).IsRequired().HasMaxLength(100);
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasIndex(x => x.ChildRegistrationId)
                .IsUnique()
                .HasFilter("\"CheckOutUtc\" IS NULL");
            entity.HasOne(x => x.ChildRegistration)
                .WithMany(x => x.AttendanceRecords)
                .HasForeignKey(x => x.ChildRegistrationId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<AuthorizedPickupPerson>()
                .WithMany()
                .HasForeignKey(x => x.AuthorizedPickupPersonId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ServiceOffering>(entity =>
        {
            entity.HasKey(offering => offering.Id);
            entity.HasIndex(offering => offering.Name).IsUnique();
            entity.Property(offering => offering.Name)
                .IsRequired()
                .HasMaxLength(100);
            entity.Property(offering => offering.Description)
                .IsRequired()
                .HasMaxLength(500);
            entity.Property(offering => offering.Price)
                .HasPrecision(10, 2);
            entity.Property(offering => offering.PriceUnit)
                .IsRequired()
                .HasMaxLength(20);
            entity.Property(offering => offering.OperatingHours)
                .HasMaxLength(500);
            entity.Property(offering => offering.RequiresMembership)
                .IsRequired();
            entity.Property(offering => offering.IncludedWithMembership)
                .IsRequired();
            entity.Property(offering => offering.IsActive)
                .IsRequired();
        });

        modelBuilder.Entity<Membership>(entity =>
        {
            entity.HasKey(membership => membership.Id);
            entity.HasIndex(membership => membership.Name).IsUnique();
            entity.Property(membership => membership.Name)
                .IsRequired()
                .HasMaxLength(100);
            entity.Property(membership => membership.Price)
                .HasPrecision(10, 2);
            entity.Property(membership => membership.PriceUnit)
                .IsRequired()
                .HasMaxLength(20);
            entity.Property(membership => membership.Description)
                .IsRequired()
                .HasMaxLength(500);
            entity.Property(membership => membership.IsActive)
                .IsRequired();
        });

        modelBuilder.Entity<Member>(entity =>
        {
            entity.HasKey(member => member.Id);
            entity.Property(member => member.Name)
                .IsRequired()
                .HasMaxLength(100);
            entity.Property(member => member.Email)
                .IsRequired()
                .HasMaxLength(254);
            entity.HasIndex(member => member.IdentityUserId).IsUnique();
            entity.Property(member => member.IdentityUserId)
                .HasMaxLength(450);
            entity.HasOne(member => member.Membership)
                .WithMany(membership => membership.Members)
                .HasForeignKey(member => member.MembershipId)
                .IsRequired(false);
            entity.HasOne(member => member.IdentityUser)
                .WithOne(user => user.Member)
                .HasForeignKey<Member>(member => member.IdentityUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<MembershipSubscription>(entity =>
        {
            entity.HasKey(subscription => subscription.Id);
            entity.Property(subscription => subscription.Status)
                .HasConversion<string>()
                .IsRequired()
                .HasMaxLength(24);
            entity.HasIndex(subscription => subscription.MemberId)
                .IsUnique()
                .HasFilter("\"Status\" = 'Active'");
            entity.HasIndex(subscription => subscription.PaymentTransactionId)
                .IsUnique()
                .HasFilter("\"PaymentTransactionId\" IS NOT NULL");
            entity.HasOne(subscription => subscription.Member)
                .WithMany(member => member.MembershipSubscriptions)
                .HasForeignKey(subscription => subscription.MemberId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(subscription => subscription.Membership)
                .WithMany(membership => membership.Subscriptions)
                .HasForeignKey(subscription => subscription.MembershipId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(subscription => subscription.PaymentTransaction)
                .WithOne(payment => payment.Subscription)
                .HasForeignKey<MembershipSubscription>(subscription => subscription.PaymentTransactionId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PaymentTransaction>(entity =>
        {
            entity.HasKey(payment => payment.Id);
            entity.HasIndex(payment => payment.IdempotencyKey)
                .IsUnique();
            entity.HasIndex(payment => new { payment.MemberId, payment.CreatedUtc });
            entity.HasIndex(payment => payment.MemberId)
                .IsUnique()
                .HasFilter("\"Status\" = 'PendingReview' AND \"MembershipId\" IS NOT NULL");
            entity.HasIndex(payment => payment.AppointmentId)
                .IsUnique()
                .HasFilter("\"AppointmentId\" IS NOT NULL AND \"Status\" = 'Approved'");
            entity.Property(payment => payment.Amount)
                .HasPrecision(10, 2);
            entity.Property(payment => payment.Purpose)
                .IsRequired()
                .HasMaxLength(200);
            entity.Property(payment => payment.OutcomeMessage)
                .HasMaxLength(250);
            entity.Property(payment => payment.IdempotencyKey)
                .IsRequired()
                .HasMaxLength(100);
            entity.Property(payment => payment.Status)
                .HasConversion<string>()
                .IsRequired()
                .HasMaxLength(24);
            entity.Property(payment => payment.CreatedUtc)
                .IsRequired();
            entity.Property(payment => payment.ProcessedByIdentityUserId)
                .HasMaxLength(450);
            entity.Property(payment => payment.MockPaymentReference)
                .HasMaxLength(100);
            entity.Property(payment => payment.ReceiptReference)
                .HasMaxLength(100);
            entity.ToTable(table => table.HasCheckConstraint(
                "CK_PaymentTransactions_PurchaseReference",
                "(\"MembershipId\" IS NOT NULL AND \"AppointmentId\" IS NULL) OR (\"MembershipId\" IS NULL AND \"AppointmentId\" IS NOT NULL)"));
            entity.HasOne(payment => payment.Member)
                .WithMany()
                .HasForeignKey(payment => payment.MemberId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(payment => payment.Membership)
                .WithMany()
                .HasForeignKey(payment => payment.MembershipId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(payment => payment.Appointment)
                .WithMany()
                .HasForeignKey(payment => payment.AppointmentId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(payment => payment.ProcessedByIdentityUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Appointment>(entity =>
        {
            entity.HasKey(appointment => appointment.Id);
            entity.Property(appointment => appointment.StartsAt)
                .IsRequired();
            entity.Property(appointment => appointment.EndsAt)
                .IsRequired();
            entity.HasOne(appointment => appointment.Member)
                .WithMany(member => member.Appointments)
                .HasForeignKey(appointment => appointment.MemberId)
                .IsRequired();
            entity.HasOne(appointment => appointment.ServiceOffering)
                .WithMany(offering => offering.Appointments)
                .HasForeignKey(appointment => appointment.ServiceOfferingId)
                .IsRequired();
            entity.Property(appointment => appointment.Status)
                .IsRequired()
                .HasMaxLength(32);
            entity.Property(appointment => appointment.PaymentStatus)
                .IsRequired()
                .HasMaxLength(32);
            entity.HasOne(appointment => appointment.Employee)
                .WithMany(employee => employee.Appointments)
                .HasForeignKey(appointment => appointment.EmployeeId)
                .IsRequired();
        });

        modelBuilder.Entity<Employee>(entity =>
        {
            entity.HasKey(employee => employee.Id);
            entity.HasIndex(e => e.IdentityUserId).IsUnique();
            entity.HasOne<ApplicationUser>().WithOne().HasForeignKey<Employee>(e => e.IdentityUserId).OnDelete(DeleteBehavior.Restrict);
            entity.Property(employee => employee.Name)
                .IsRequired()
                .HasMaxLength(100);
            entity.Property(employee => employee.Email)
                .IsRequired()
                .HasMaxLength(254);
            entity.Property(employee => employee.Role)
                .IsRequired()
                .HasMaxLength(50);
            entity.Property(employee => employee.Qualifications)
                .IsRequired()
                .HasMaxLength(500);
            entity.Property(employee => employee.Status)
                .IsRequired()
                .HasMaxLength(20);
        });

        modelBuilder.Entity<Facility>(entity =>
        {
            entity.HasKey(facility => facility.Id);
            entity.Property(facility => facility.Name)
                .IsRequired()
                .HasMaxLength(100);
            entity.Property(facility => facility.Capacity)
                .IsRequired();
            entity.Property(facility => facility.Availability)
                .IsRequired()
                .HasMaxLength(500);
        });

        modelBuilder.Entity<ClassOrEvent>(entity =>
        {
            entity.HasKey(activity => activity.Id);
            entity.Property(activity => activity.Name)
                .IsRequired()
                .HasMaxLength(100);
            entity.Property(activity => activity.ActivityType)
                .IsRequired()
                .HasMaxLength(50);
            entity.Property(activity => activity.StartsAt)
                .IsRequired();
            entity.Property(activity => activity.EndsAt)
                .IsRequired();
            entity.Property(activity => activity.Capacity)
                .IsRequired();
            entity.Property(activity => activity.Status)
                .IsRequired()
                .HasMaxLength(32);
            entity.HasOne(activity => activity.Employee)
                .WithMany(employee => employee.ClassOrEvents)
                .HasForeignKey(activity => activity.EmployeeId)
                .IsRequired();
            entity.HasOne(activity => activity.Facility)
                .WithMany(facility => facility.ClassOrEvents)
                .HasForeignKey(activity => activity.FacilityId)
                .IsRequired();
        });
    }
}