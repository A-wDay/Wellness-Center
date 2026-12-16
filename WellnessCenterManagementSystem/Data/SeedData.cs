using Microsoft.EntityFrameworkCore;
using WellnessCenterManagementSystem.Models;

namespace WellnessCenterManagementSystem.Data;

public class SeedData
{
    public static void Initialize(IServiceProvider serviceProvider)
    {
        using var context = new ApplicationDbContext(
            serviceProvider.GetRequiredService<
                DbContextOptions<ApplicationDbContext>>());

        if (context == null || context.ServiceOfferings == null)
        {
            throw new NullReferenceException(
                "Null ApplicationDbContext or ServiceOfferings DbSet");
        }

        /* If there are already services, don't re-seed
        if (context.ServiceOfferings.Any())
        {
            return;
        }
        */

        context.ServiceOfferings.RemoveRange(context.ServiceOfferings);
        context.SaveChanges();

        context.ServiceOfferings.AddRange(
                new ServiceOffering
                {
                    Name = "Gym Access",
                    Description = "Use of cardio machines, weight equipment, and other gym facilities.",
                    Price = 0.00m,
                    PriceUnit = "included",
                    DurationMinutes = 0,
                    OperatingHours = "Daily, 5:00 AM-10:00 PM",
                    RequiresMembership = true,
                    IsActive = true
                },
                new ServiceOffering
                {
                    Name = "Sauna Access",
                    Description = "Relaxation and recovery in the wellness center sauna.",
                    Price = 0.00m,
                    PriceUnit = "included",
                    DurationMinutes = 0,
                    OperatingHours = "Monday-Saturday, 9:00 AM-6:00 PM",
                    RequiresMembership = true,
                    IsActive = true
                },
                new ServiceOffering
                {
                    Name = "Pool Access",
                    Description = "Access to the indoor swimming pool for recreation and exercise.",
                    Price = 0.00m,
                    PriceUnit = "included",
                    DurationMinutes = 0,
                    OperatingHours = "Monday-Saturday, 9:00 AM-6:00 PM",
                    RequiresMembership = true,
                    IsActive = true
                },
                new ServiceOffering
                {
                    Name = "Gymnasium Access",
                    Description = "Use of indoor courts and open space for sports and recreational activities.",
                    Price = 0.00m,
                    PriceUnit = "included",
                    DurationMinutes = 0,
                    OperatingHours = "Monday-Friday, 6:00 AM-8:00 PM",
                    RequiresMembership = true,
                    IsActive = true
                },
                new ServiceOffering
                {
                    Name = "Guided Personal Training",
                    Description = "One-on-one coaching with customized workouts and fitness guidance.",
                    Price = 50.00m,
                    PriceUnit = "per session",
                    DurationMinutes = 50,
                    OperatingHours = "Monday-Saturday, 6:00 AM-8:00 PM",
                    RequiresMembership = true,
                    IsActive = true
                },
                new ServiceOffering
                {
                    Name = "Strength Training",
                    Description = "Guided workouts using weights and resistance equipment to build strength.",
                    Price = 25.00m,
                    PriceUnit = "per session",
                    DurationMinutes = 60,
                    OperatingHours = "Monday-Friday, 6:00 AM-8:00 PM",
                    RequiresMembership = true,
                    IsActive = true
                },
                new ServiceOffering
                {
                    Name = "Swimming Lessons",
                    Description = "Instructor-led swimming instruction for beginners and experienced swimmers.",
                    Price = 30.00m,
                    PriceUnit = "per session",
                    DurationMinutes = 45,
                    OperatingHours = "Monday-Saturday, 9:00 AM-6:00 PM",
                    RequiresMembership = true,
                    IsActive = true
                },
                new ServiceOffering
                {
                    Name = "Yoga and Pilates",
                    Description = "Group classes focused on flexibility, balance, posture, and core strength.",
                    Price = 20.00m,
                    PriceUnit = "per session",
                    DurationMinutes = 60,
                    OperatingHours = "Monday-Saturday, 9:00 AM-6:00 PM",
                    RequiresMembership = true,
                    IsActive = true
                },
                new ServiceOffering
                {
                    Name = "Massage Therapy",
                    Description = "Professional massage to relieve muscle tension and support recovery.",
                    Price = 70.00m,
                    PriceUnit = "per session",
                    DurationMinutes = 60,
                    OperatingHours = "Monday-Saturday, 9:00 AM-6:00 PM",
                    RequiresMembership = true,
                    IsActive = true
                },
                new ServiceOffering
                {
                    Name = "Physical Therapy",
                    Description = "Personalized rehabilitation to improve mobility and recover from injuries.",
                    Price = 90.00m,
                    PriceUnit = "per session",
                    DurationMinutes = 60,
                    OperatingHours = "Monday-Saturday, 9:00 AM-6:00 PM",
                    RequiresMembership = true,
                    IsActive = true
                },
                new ServiceOffering
                {
                    Name = "Health Counseling",
                    Description = "Personalized guidance on nutrition, wellness, and healthy lifestyle habits.",
                    Price = 50.00m,
                    PriceUnit = "per session",
                    DurationMinutes = 45,
                    OperatingHours = "Monday-Saturday, 9:00 AM-6:00 PM",
                    RequiresMembership = true,
                    IsActive = true
                },
                new ServiceOffering
                {
                    Name = "Child Care Events",
                    Description = "Supervised activities and childcare for children during scheduled events.",
                    Price = 30.00m,
                    PriceUnit = "per event",
                    DurationMinutes = 120,
                    OperatingHours = "Select days",
                    RequiresMembership = true,
                    IsActive = true
                }
            );

        context.SaveChanges();
    }
}
