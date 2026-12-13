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
    }
}