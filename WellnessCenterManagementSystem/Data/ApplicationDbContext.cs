using Microsoft.EntityFrameworkCore;
using WellnessCenterManagementSystem.Models;

namespace WellnessCenterManagementSystem.Data;

public class ApplicationDbContext : DbContext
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

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<ServiceOffering>(entity =>
        {
            entity.HasKey(offering => offering.Id);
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
            entity.Property(offering => offering.DurationMinutes)
                .IsRequired();
            entity.Property(offering => offering.OperatingHours)
                .IsRequired()
                .HasMaxLength(500);
            entity.Property(offering => offering.RequiresMembership)
                .IsRequired();
            entity.Property(offering => offering.IsActive)
                .IsRequired();
        });

        modelBuilder.Entity<Membership>(entity =>
        {
            entity.HasKey(membership => membership.Id);
            entity.Property(membership => membership.Name)
                .IsRequired()
                .HasMaxLength(100);
            entity.Property(membership => membership.Price)
                .HasPrecision(10, 2);
            entity.Property(membership => membership.PriceUnit)
                .IsRequired()
                .HasMaxLength(20);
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
            entity.HasOne(member => member.Membership)
                .WithMany(membership => membership.Members)
                .HasForeignKey(member => member.MembershipId);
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
    }
}