using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WellnessCenterManagementSystem.Data;
using WellnessCenterManagementSystem.Models;
using WellnessCenterManagementSystem.Pages;

namespace WellnessCenterManagementSystem.Tests;

public sealed class FitnessProgressTests : IAsyncLifetime
{
    private SqliteConnection _connection = null!;
    private ServiceProvider _serviceProvider = null!;

    public async Task InitializeAsync()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        await _connection.OpenAsync();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContextFactory<ApplicationDbContext>(options => options.UseSqlite(_connection));
        services.AddIdentityCore<ApplicationUser>()
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>();

        _serviceProvider = services.BuildServiceProvider();
        await using var scope = _serviceProvider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        await _serviceProvider.DisposeAsync();
        await _connection.DisposeAsync();
    }

    [Fact]
    public async Task AssignedFitnessInstructorCanSaveProgressAndWorkoutPlan()
    {
        await using var scope = _serviceProvider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var instructor = await CreateUserAsync(scope.ServiceProvider, users, "FitnessInstructor", "coach@example.test");
        var member = await CreateMemberAsync(db, users, scope.ServiceProvider, "member@example.test");
        db.ClientAssignments.Add(new ClientAssignment { SpecialistId = instructor.Id, MemberId = member.Id });
        await db.SaveChangesAsync();

        var page = CreatePage(db, users, instructor.Id);
        Assert.IsType<PageResult>(await page.OnGetAsync(member.Id, null));
        page.Input = new RecordsModel.Entry
        {
            Progress = "Completed three sessions this week.",
            WorkoutPlanTitle = "Strength foundation",
            WorkoutPlanDetails = "Squats and rows, three sets each."
        };

        Assert.IsType<RedirectToPageResult>(await page.OnPostAsync(member.Id));
        var saved = await db.ClientRecords.AsNoTracking().SingleAsync();
        Assert.Equal(member.Id, saved.MemberId);
        Assert.Equal(instructor.Id, saved.SpecialistId);
        Assert.Equal("Completed three sessions this week.", saved.Progress);
        Assert.Equal("Strength foundation", saved.WorkoutPlanTitle);
        Assert.Equal("Squats and rows, three sets each.", saved.WorkoutPlanDetails);
    }

    [Fact]
    public async Task InstructorCannotReadOrWriteUnassignedMemberRecords()
    {
        await using var scope = _serviceProvider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var instructor = await CreateUserAsync(scope.ServiceProvider, users, "FitnessInstructor", "coach@example.test");
        var assignedMember = await CreateMemberAsync(db, users, scope.ServiceProvider, "assigned@example.test");
        var unassignedMember = await CreateMemberAsync(db, users, scope.ServiceProvider, "unassigned@example.test");
        db.ClientAssignments.Add(new ClientAssignment { SpecialistId = instructor.Id, MemberId = assignedMember.Id });
        await db.SaveChangesAsync();

        var page = CreatePage(db, users, instructor.Id);
        Assert.Equal(403, Assert.IsType<StatusCodeResult>(
            await page.OnGetAsync(unassignedMember.Id, null)).StatusCode);
        Assert.Equal(403, Assert.IsType<StatusCodeResult>(
            await page.OnPostAsync(unassignedMember.Id)).StatusCode);
        Assert.Empty(await db.ClientRecords.ToListAsync());
    }

    [Fact]
    public async Task MemberCanReadOwnFitnessRecordsButCannotWriteThem()
    {
        await using var scope = _serviceProvider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var instructor = await CreateUserAsync(scope.ServiceProvider, users, "FitnessInstructor", "coach@example.test");
        var memberUser = await CreateUserAsync(scope.ServiceProvider, users, "Member", "member@example.test");
        var member = await CreateMemberAsync(db, memberUser);
        db.ClientRecords.Add(new ClientRecord
        {
            MemberId = member.Id,
            SpecialistId = instructor.Id,
            Progress = "Improved endurance.",
            WorkoutPlanTitle = "Cardio base",
            WorkoutPlanDetails = "Walk or cycle for 25 minutes.",
            CreatedUtc = DateTime.UtcNow,
            UpdatedUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var page = CreatePage(db, users, memberUser.Id);
        Assert.IsType<PageResult>(await page.OnGetAsync(null, null));
        Assert.False(page.Specialist);
        Assert.Equal("Cardio base", Assert.Single(page.History).WorkoutPlanTitle);
        page.Input = new RecordsModel.Entry { Progress = "Attempted unauthorized edit." };

        Assert.Equal(403, Assert.IsType<StatusCodeResult>(
            await page.OnPostAsync(member.Id)).StatusCode);
        Assert.Equal("Improved endurance.", (await db.ClientRecords.AsNoTracking().SingleAsync()).Progress);
    }

    [Fact]
    public async Task WorkoutPlanRequiresBothTitleAndDetails()
    {
        await using var scope = _serviceProvider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var instructor = await CreateUserAsync(scope.ServiceProvider, users, "FitnessInstructor", "coach@example.test");
        var member = await CreateMemberAsync(db, users, scope.ServiceProvider, "member@example.test");
        db.ClientAssignments.Add(new ClientAssignment { SpecialistId = instructor.Id, MemberId = member.Id });
        await db.SaveChangesAsync();

        var page = CreatePage(db, users, instructor.Id);
        page.Input = new RecordsModel.Entry { WorkoutPlanTitle = "Incomplete plan" };

        Assert.IsType<PageResult>(await page.OnPostAsync(member.Id));
        Assert.False(page.ModelState.IsValid);
        Assert.Empty(await db.ClientRecords.ToListAsync());
    }

    private static RecordsModel CreatePage(
        ApplicationDbContext db,
        UserManager<ApplicationUser> users,
        string userId)
    {
        var page = new RecordsModel(db, users);
        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, userId)], "test"))
        };
        page.PageContext = new PageContext { HttpContext = httpContext };
        return page;
    }

    private static async Task<ApplicationUser> CreateUserAsync(
        IServiceProvider services,
        UserManager<ApplicationUser> users,
        string role,
        string email)
    {
        var roles = services.GetRequiredService<RoleManager<IdentityRole>>();
        if (!await roles.RoleExistsAsync(role))
            Assert.True((await roles.CreateAsync(new IdentityRole(role))).Succeeded);

        var user = new ApplicationUser { UserName = email, Email = email, FullName = "Test User" };
        var result = await users.CreateAsync(user, "TestPass1!");
        Assert.True(result.Succeeded, string.Join("; ", result.Errors.Select(error => error.Description)));
        var roleResult = await users.AddToRoleAsync(user, role);
        Assert.True(roleResult.Succeeded, string.Join("; ", roleResult.Errors.Select(error => error.Description)));
        return user;
    }

    private static async Task<Member> CreateMemberAsync(
        ApplicationDbContext db,
        UserManager<ApplicationUser> users,
        IServiceProvider services,
        string email)
    {
        var user = await CreateUserAsync(services, users, "Member", email);
        return await CreateMemberAsync(db, user);
    }

    private static async Task<Member> CreateMemberAsync(ApplicationDbContext db, ApplicationUser user)
    {
        var member = new Member { Name = user.FullName, Email = user.Email!, IdentityUserId = user.Id };
        db.Members.Add(member);
        await db.SaveChangesAsync();
        return member;
    }
}
