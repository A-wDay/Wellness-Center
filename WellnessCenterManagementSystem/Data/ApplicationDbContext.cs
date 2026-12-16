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
    public DbSet<ClassRegistration> ClassRegistrations => Set<ClassRegistration>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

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
            entity.Property(offering => offering.IsAppointmentBookable)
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
            entity.HasOne(subscription => subscription.Member)
                .WithMany(member => member.MembershipSubscriptions)
                .HasForeignKey(subscription => subscription.MemberId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(subscription => subscription.Membership)
                .WithMany(membership => membership.Subscriptions)
                .HasForeignKey(subscription => subscription.MembershipId)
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
            entity.Property(activity => activity.RequiresMembership)
                .IsRequired();
            entity.HasOne(activity => activity.Employee)
                .WithMany(employee => employee.ClassOrEvents)
                .HasForeignKey(activity => activity.EmployeeId)
                .IsRequired();
            entity.HasOne(activity => activity.Facility)
                .WithMany(facility => facility.ClassOrEvents)
                .HasForeignKey(activity => activity.FacilityId)
                .IsRequired();
        });

        modelBuilder.Entity<ClassRegistration>(entity =>
        {
            entity.HasKey(registration => registration.Id);
            entity.Property(registration => registration.RegisteredAt)
                .IsRequired();
            entity.Property(registration => registration.Status)
                .IsRequired()
                .HasMaxLength(24);
            entity.HasIndex(registration => new
                {
                    registration.MemberId,
                    registration.ClassOrEventId
                })
                .IsUnique()
                .HasFilter("\"Status\" = 'Registered'");
            entity.HasOne(registration => registration.Member)
                .WithMany(member => member.ClassRegistrations)
                .HasForeignKey(registration => registration.MemberId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(registration => registration.ClassOrEvent)
                .WithMany(activity => activity.Registrations)
                .HasForeignKey(registration => registration.ClassOrEventId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}