using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using WellnessCenterManagementSystem.Data;
using WellnessCenterManagementSystem.Models;

namespace WellnessCenterManagementSystem.Services;

public static class StaffRoles
{
    public const string Admin = "SystemAdministrator";
    public const string Desk = "FrontDeskEmployee";
    public const string Specialist = "WellnessSpecialist";
    public const string FitnessInstructor = "FitnessInstructor";
    public const string ChildcareCoordinator = "ChildcareCoordinator";
    public static readonly string[] All = [Admin, Desk, Specialist, FitnessInstructor, ChildcareCoordinator];

    // Local setup only. Public registration never grants staff rights.
    public static async Task BootstrapAsync(IServiceProvider services, string email)
    {
        var db = services.GetRequiredService<ApplicationDbContext>();
        var users = services.GetRequiredService<UserManager<ApplicationUser>>();
        await using var tx = await db.Database.BeginTransactionAsync();
        if ((await users.GetUsersInRoleAsync(Admin)).Count > 0)
            throw new InvalidOperationException("An administrator already exists. Use Employees to add another.");
        var user = await users.FindByEmailAsync(email.Trim())
            ?? throw new InvalidOperationException("Register the first administrator locally before setup.");
        if (await db.Employees.AnyAsync(e => e.IdentityUserId == user.Id))
            throw new InvalidOperationException("Choose a dedicated account.");
        if (!(await users.AddToRoleAsync(user, Admin)).Succeeded)
            throw new InvalidOperationException("Could not assign administrator.");
        db.Employees.Add(new Employee { Name=user.FullName, Email=user.Email!, Role=Admin,
            IdentityUserId=user.Id, Status="Active" });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        Console.WriteLine("First administrator created. Sign in again.");
    }
}
