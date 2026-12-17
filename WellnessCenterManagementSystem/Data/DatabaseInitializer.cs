using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using WellnessCenterManagementSystem.Models;

namespace WellnessCenterManagementSystem.Data;

public sealed class DatabaseInitializer(
    ApplicationDbContext dbContext,
    RoleManager<IdentityRole> roleManager)
{
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await dbContext.Database.MigrateAsync(cancellationToken);

        foreach (var name in Services.StaffRoles.All)
        {
            if (!await roleManager.RoleExistsAsync(name) &&
                !(await roleManager.CreateAsync(new IdentityRole(name))).Succeeded)
                throw new InvalidOperationException("Could not initialize staff roles.");
        }

        if (!await roleManager.RoleExistsAsync("Member"))
        {
            var roleResult = await roleManager.CreateAsync(new IdentityRole("Member"));
            if (!roleResult.Succeeded)
            {
                var errors = string.Join("; ", roleResult.Errors.Select(error => error.Description));
                throw new InvalidOperationException($"Could not create the Member role: {errors}");
            }
        }

        if (!await dbContext.Memberships.AnyAsync(
                membership => membership.Name == "Monthly Membership",
                cancellationToken))
        {
            dbContext.Memberships.Add(new Membership
            {
                Name = "Monthly Membership",
                Price = 40m,
                PriceUnit = "month",
                Description = "Includes access to gym equipment, swimming pools, and group fitness classes. Non-member drop-in prices are shown in the service catalog.",
                IsActive = true
            });
        }

        var existingServiceNames = await dbContext.ServiceOfferings
            .Select(offering => offering.Name)
            .ToListAsync(cancellationToken);

        if (existingServiceNames.Count == 0)
        {
            dbContext.ServiceOfferings.Add(new ServiceOffering
            {
                Name = "Yoga",
                Description = "Group fitness session included with an active monthly membership; non-members may attend at the drop-in price.",
                Price = 10m,
                PriceUnit = "session",
                DurationMinutes = 60,
                OperatingHours = "Monday-Saturday, 9 AM-6 PM",
                RequiresMembership = false,
                IncludedWithMembership = true,
                IsActive = true
            });
        }

        if (existingServiceNames.Count == 0)
        {
            dbContext.ServiceOfferings.Add(new ServiceOffering
            {
                Name = "Pilates",
                Description = "Group fitness class included with an active monthly membership; non-members may attend at the drop-in price.",
                Price = 15m,
                PriceUnit = "class",
                DurationMinutes = 60,
                OperatingHours = "Monday-Saturday, 9 AM-6 PM",
                RequiresMembership = false,
                IncludedWithMembership = true,
                IsActive = true
            });
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
