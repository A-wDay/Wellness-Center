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
    }
}