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

        if (!await roleManager.RoleExistsAsync("Member"))
        {
            var roleResult = await roleManager.CreateAsync(new IdentityRole("Member"));
            if (!roleResult.Succeeded)
            {
                var errors = string.Join("; ", roleResult.Errors.Select(error => error.Description));
                throw new InvalidOperationException($"Could not create the Member role: {errors}");
            }
        }

        if (!await roleManager.RoleExistsAsync("Employee"))
        {
            var roleResult = await roleManager.CreateAsync(new IdentityRole("Employee"));
            if (!roleResult.Succeeded)
            {
                var errors = string.Join("; ", roleResult.Errors.Select(error => error.Description));
                throw new InvalidOperationException($"Could not create the Employee role: {errors}");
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

        var existingServiceNames = (await dbContext.ServiceOfferings
            .Select(offering => offering.Name)
            .ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var offering in CreateServiceOfferingSeeds())
        {
            if (existingServiceNames.Add(offering.Name))
            {
                dbContext.ServiceOfferings.Add(offering);
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private static IReadOnlyList<ServiceOffering> CreateServiceOfferingSeeds() =>
    [
        new ServiceOffering
        {
            Name = "Yoga",
            Description = "Guided group yoga classes for all experience types.",
            Price = 10m,
            PriceUnit = "session",
            DurationMinutes = 60,
            OperatingHours = "Monday-Saturday, 9 AM-6 PM",
            IncludedWithMembership = true,
            IsActive = true
        },
        new ServiceOffering
        {
            Name = "Pilates",
            Description = "Exercise classes designed to improve core strength, posture, flexibility, and overall body control.",
            Price = 15m,
            PriceUnit = "class",
            DurationMinutes = 60,
            OperatingHours = "Monday-Saturday, 9 AM-6 PM",
            IncludedWithMembership = true,
            IsActive = true
        },
        new ServiceOffering
        {
            Name = "Strength Training",
            Description = "Guided exercise sessions using weights, and other equipment to improve muscle strength.",
            Price = 15m,
            PriceUnit = "session",
            DurationRange = "30-60 minutes",
            OperatingHours = "Monday-Friday, 6 AM-8 PM",
            IsActive = true
        },
        new ServiceOffering
        {
            Name = "Personal Training",
            Description = "One on one fitness session with a trainer who creates personalized workout plans based on fitness goals.",
            Price = 30m,
            PriceUnit = "session",
            DurationRange = "1-2 Hours",
            OperatingHours = "Monday-Saturday 6 AM-8 PM",
            IsActive = true
        },
        new ServiceOffering
        {
            Name = "Swimming Lessons",
            Description = "Swimming instructions for beginners and experienced swimmers.",
            Price = 25m,
            PriceUnit = "session",
            DurationRange = "30-60 minutes",
            OperatingHours = "Monday-Saturday, 9 AM-6 PM",
            IsActive = true
        },
        new ServiceOffering
        {
            Name = "Gymnasiums",
            Description = "Provides access to indoor facilities and equipment for recreational activities and workouts.",
            Price = 0m,
            PriceUnit = "Free with membership",
            OperatingHours = "Monday-Friday, 6 AM-8 PM",
            RequiresMembership = true,
            IncludedWithMembership = true,
            IsActive = true
        },
        new ServiceOffering
        {
            Name = "Childcare Events",
            Description = "Supervised childcare activities that allow parents to participate in wellness center services.",
            Price = 10m,
            PriceUnit = "child",
            DurationRange = "1-2 Hours",
            OperatingHours = "Select days",
            IsActive = true
        },
        new ServiceOffering
        {
            Name = "Nutrition Counseling",
            Description = "Individual consultations with a nutrition professional to develop meal plans and healthy eating habits.",
            Price = 30m,
            PriceUnit = "session",
            DurationRange = "30-60 Minutes",
            OperatingHours = "Monday-Saturday, 9 AM-6 PM",
            IsActive = true
        },
        new ServiceOffering
        {
            Name = "Fitness Counseling",
            Description = "Consultations that evaluate fitness levels and help individuals establish exercise routines and realistic fitness goals.",
            Price = 30m,
            PriceUnit = "session",
            DurationRange = "30-60 Minutes",
            OperatingHours = "Monday-Saturday, 9 AM-6 PM",
            IsActive = true
        },
        new ServiceOffering
        {
            Name = "Physical Therapy",
            Description = "Rehabilitation services provided by a licensed physical therapist to help individuals recover from injuries.",
            Price = 75m,
            PriceUnit = "session",
            DurationRange = "60-90 Minutes",
            OperatingHours = "Monday-Saturday, 9 AM-6 PM",
            IsActive = true
        },
        new ServiceOffering
        {
            Name = "Massage Therapy",
            Description = "Professional massage services to reduce muscle tension and improve recovery after physical activity.",
            Price = 40m,
            PriceUnit = "session",
            DurationRange = "30-60 Minutes",
            OperatingHours = "Monday-Saturday, 9 AM-6 PM",
            IsActive = true
        },
        new ServiceOffering
        {
            Name = "Sauna",
            Description = "Provides access to saunas to promote relaxation and help relieve muscle tension.",
            Price = 0m,
            PriceUnit = "Free with membership",
            OperatingHours = "Monday-Saturday, 9 AM-6 PM",
            RequiresMembership = true,
            IncludedWithMembership = true,
            IsActive = true
        },
        new ServiceOffering
        {
            Name = "Gym Access",
            Description = "Provides a fully equipped gym area containing treadmills, weight machines, free weights, and other workout equipment.",
            Price = 0m,
            PriceUnit = "Free with membership",
            OperatingHours = "Monday-Friday, 6 AM-8 PM",
            RequiresMembership = true,
            IncludedWithMembership = true,
            IsActive = true
        }
    ];
}
