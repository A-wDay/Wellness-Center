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
    public DbSet<Provider> Providers => Set<Provider>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<ServiceOffering>(entity =>
        {
            entity.HasKey(offering => offering.Id);
            entity.Property(offering => offering.Name)
                .IsRequired()
                .HasMaxLength(100);
            entity.Property(offering => offering.PriceUnit)
                .IsRequired()
                .HasMaxLength(20);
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
            entity.HasOne(appointment => appointment.Provider)
                .WithMany(provider => provider.Appointments)
                .HasForeignKey(appointment => appointment.ProviderId)
                .IsRequired();
        });

        modelBuilder.Entity<Provider>(entity =>
        {
            entity.HasKey(provider => provider.Id);
            entity.Property(provider => provider.Name)
                .IsRequired()
                .HasMaxLength(100);
            entity.Property(provider => provider.Email)
                .IsRequired()
                .HasMaxLength(254);
        });
    }
}