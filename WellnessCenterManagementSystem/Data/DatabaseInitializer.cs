using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using WellnessCenterManagementSystem.Models;

namespace WellnessCenterManagementSystem.Data;

public sealed class DatabaseInitializer(
    ApplicationDbContext dbContext,
    RoleManager<IdentityRole> roleManager,
    TimeProvider timeProvider)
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

        var existingServices = await dbContext.ServiceOfferings.ToListAsync(cancellationToken);
        var yoga = existingServices.SingleOrDefault(offering =>
            offering.Name.Equals("Yoga", StringComparison.OrdinalIgnoreCase));

        if (yoga is null)
        {
            yoga = new ServiceOffering
            {
                Name = "Yoga",
                Description = "Group fitness session included with an active monthly membership; non-members may attend at the drop-in price.",
                Price = 10m,
                PriceUnit = "session",
                DurationMinutes = 60,
                OperatingHours = "Monday-Saturday, 9 AM-6 PM",
                RequiresMembership = false,
                IncludedWithMembership = true,
                IsAppointmentBookable = false,
                IsActive = true
            };
            dbContext.ServiceOfferings.Add(yoga);
        }

        yoga.IsAppointmentBookable = false;
        var pilates = existingServices.SingleOrDefault(offering =>
            offering.Name.Equals("Pilates", StringComparison.OrdinalIgnoreCase));
        if (pilates is null)
        {
            pilates = new ServiceOffering
            {
                Name = "Pilates",
                Description = "Group fitness class included with an active monthly membership; non-members may attend at the drop-in price.",
                Price = 15m,
                PriceUnit = "class",
                DurationMinutes = 60,
                OperatingHours = "Monday-Saturday, 9 AM-6 PM",
                RequiresMembership = false,
                IncludedWithMembership = true,
                IsAppointmentBookable = false,
                IsActive = true
            };
            dbContext.ServiceOfferings.Add(pilates);
        }

        pilates.IsAppointmentBookable = false;
        var personalTraining = existingServices.SingleOrDefault(offering =>
            offering.Name.Equals("Personal Training", StringComparison.OrdinalIgnoreCase));
        if (personalTraining is null)
        {
            personalTraining = new ServiceOffering
            {
                Name = "Personal Training",
                Description = "One-on-one training session with a fitness instructor.",
                Price = 30m,
                PriceUnit = "session",
                DurationMinutes = 60,
                OperatingHours = "Monday-Saturday, 6 AM-8 PM",
                RequiresMembership = false,
                IncludedWithMembership = false,
                IsAppointmentBookable = true,
                IsActive = true
            };
            dbContext.ServiceOfferings.Add(personalTraining);
        }

        personalTraining.IsAppointmentBookable = true;

        if (!await dbContext.Employees.AnyAsync(cancellationToken) &&
            !await dbContext.Facilities.AnyAsync(cancellationToken) &&
            !await dbContext.ClassOrEvents.AnyAsync(cancellationToken))
        {
            var instructor = new Employee
            {
                Name = "Demo Instructor",
                Email = "demo.instructor@example.test",
                Role = "Fitness Instructor",
                Qualifications = "Demonstration schedule",
                Status = "Active"
            };
            var studio = new Facility
            {
                Name = "Wellness Studio",
                Capacity = 12,
                Availability = "Monday-Saturday, 9 AM-6 PM"
            };
            var today = DateOnly.FromDateTime(timeProvider.GetLocalNow().DateTime);
            var yogaStartsAt = NextDemoClassTime(today, 1);
            var pilatesStartsAt = NextDemoClassTime(DateOnly.FromDateTime(yogaStartsAt), 1);

            dbContext.ClassOrEvents.AddRange(
                new ClassOrEvent
                {
                    Name = "Yoga Basics",
                    ActivityType = "Group Fitness",
                    Employee = instructor,
                    Facility = studio,
                    StartsAt = yogaStartsAt,
                    EndsAt = yogaStartsAt.AddHours(1),
                    Capacity = studio.Capacity,
                    Status = "Scheduled",
                    RequiresMembership = false
                },
                new ClassOrEvent
                {
                    Name = "Pilates Fundamentals",
                    ActivityType = "Group Fitness",
                    Employee = instructor,
                    Facility = studio,
                    StartsAt = pilatesStartsAt,
                    EndsAt = pilatesStartsAt.AddHours(1),
                    Capacity = studio.Capacity,
                    Status = "Scheduled",
                    RequiresMembership = false
                });
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private static DateTime NextDemoClassTime(DateOnly today, int minimumDaysAhead)
    {
        var date = today.AddDays(minimumDaysAhead);
        while (date.DayOfWeek == DayOfWeek.Sunday)
        {
            date = date.AddDays(1);
        }

        return date.ToDateTime(new TimeOnly(10, 0));
    }
}
