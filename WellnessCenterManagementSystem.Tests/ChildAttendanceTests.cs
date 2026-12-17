using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Routing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WellnessCenterManagementSystem.Data;
using WellnessCenterManagementSystem.Models;
using WellnessCenterManagementSystem.Pages;
using WellnessCenterManagementSystem.Services;

namespace WellnessCenterManagementSystem.Tests;

public sealed class ChildAttendanceTests : IAsyncLifetime
{
    private readonly DateTimeOffset _now = new(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);
    private SqliteConnection _connection = null!;
    private ServiceProvider _serviceProvider = null!;
    private string _coordinatorId = null!;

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
        services.AddSingleton<TimeProvider>(new FixedTimeProvider(_now));
        services.AddScoped<ChildAttendanceService>();

        _serviceProvider = services.BuildServiceProvider();
        await using (var scope = _serviceProvider.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await db.Database.MigrateAsync();
        }
        var adult = await CreateUserInRoleAsync("guardian@example.test", "Member");
        await using (var scope = _serviceProvider.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.Members.Add(new Member { Name="Morgan Rivera", Email=adult.Email!, IdentityUserId=adult.Id });
            await db.SaveChangesAsync();
        }
        _coordinatorId = (await CreateUserInRoleAsync(
            "coordinator@example.test", AttendanceModel.CoordinatorRole)).Id;
    }

    public async Task DisposeAsync()
    {
        await _serviceProvider.DisposeAsync();
        await _connection.DisposeAsync();
    }

    [Fact]
    public async Task CheckInAndCheckOutPersistTheSelectedAuthorizedPickupPerson()
    {
        await using var scope = _serviceProvider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var child = await RegisterChildAsync(db);
        var service = scope.ServiceProvider.GetRequiredService<ChildAttendanceService>();

        Assert.Equal(AttendanceResult.Success, await service.CheckInAsync(child.Id, _coordinatorId));
        Assert.Equal(AttendanceResult.Success,
            await service.CheckOutAsync(child.Id, child.AuthorizedPickupPersons.Single().Id, _coordinatorId));

        var record = await db.ChildAttendanceRecords.SingleAsync();
        Assert.Equal(_coordinatorId, record.CheckedInByUserId);
        Assert.Equal(_coordinatorId, record.CheckedOutByUserId);
        Assert.Equal(_now.UtcDateTime, record.CheckInUtc);
        Assert.Equal(_now.UtcDateTime, record.CheckOutUtc);
        Assert.Equal(child.AuthorizedPickupPersons.Single().Id, record.AuthorizedPickupPersonId);
        Assert.Equal("Jamie Rivera", record.PickedUpByName);

        Assert.Equal(AttendanceResult.Success, await service.CheckInAsync(child.Id, _coordinatorId));
        Assert.Equal(2, await db.ChildAttendanceRecords.CountAsync());
    }

    [Fact]
    public async Task CheckInRejectsAnUnregisteredChild()
    {
        await using var scope = _serviceProvider.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ChildAttendanceService>();

        Assert.Equal(AttendanceResult.ChildNotRegistered, await service.CheckInAsync(404, _coordinatorId));
        Assert.Equal(AttendanceResult.ChildNotRegistered, await service.CheckOutAsync(404, 1, _coordinatorId));
        Assert.Empty(await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>()
            .ChildAttendanceRecords.ToListAsync());
    }

    [Fact]
    public async Task CheckInRejectsADuplicateWhileTheChildIsStillCheckedIn()
    {
        await using var scope = _serviceProvider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var child = await RegisterChildAsync(db);
        var service = scope.ServiceProvider.GetRequiredService<ChildAttendanceService>();
        Assert.Equal(AttendanceResult.Success, await service.CheckInAsync(child.Id, _coordinatorId));

        Assert.Equal(AttendanceResult.AlreadyCheckedIn, await service.CheckInAsync(child.Id, _coordinatorId));
        Assert.Single(await db.ChildAttendanceRecords.ToListAsync());
    }

    [Fact]
    public async Task AttendanceServiceRejectsAUserWithoutTheCoordinatorRole()
    {
        await using var scope = _serviceProvider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var child = await RegisterChildAsync(db);
        var member = await CreateUserInRoleAsync("other-member@example.test", "Member");
        var service = scope.ServiceProvider.GetRequiredService<ChildAttendanceService>();

        Assert.Equal(AttendanceResult.UnauthorizedCoordinator,
            await service.CheckInAsync(child.Id, member.Id));
        Assert.Empty(await db.ChildAttendanceRecords.ToListAsync());
    }

    [Fact]
    public async Task CheckOutRejectsAPickupPersonAuthorizedForAnotherChild()
    {
        await using var scope = _serviceProvider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var child = await RegisterChildAsync(db);
        var otherChild = await RegisterChildAsync(db, "Taylor Rivera", "Alex Rivera");
        var service = scope.ServiceProvider.GetRequiredService<ChildAttendanceService>();
        await service.CheckInAsync(child.Id, _coordinatorId);

        Assert.Equal(AttendanceResult.UnauthorizedPickup,
            await service.CheckOutAsync(child.Id, otherChild.AuthorizedPickupPersons.Single().Id, _coordinatorId));
        Assert.Null((await db.ChildAttendanceRecords.SingleAsync()).CheckOutUtc);
    }

    [Fact]
    public async Task CheckOutRejectsASecondCheckoutForTheSameAttendanceSession()
    {
        await using var scope = _serviceProvider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var child = await RegisterChildAsync(db);
        var service = scope.ServiceProvider.GetRequiredService<ChildAttendanceService>();
        var pickupPersonId = child.AuthorizedPickupPersons.Single().Id;
        await service.CheckInAsync(child.Id, _coordinatorId);
        Assert.Equal(AttendanceResult.Success, await service.CheckOutAsync(child.Id, pickupPersonId, _coordinatorId));

        Assert.Equal(AttendanceResult.AlreadyCheckedOut,
            await service.CheckOutAsync(child.Id, pickupPersonId, _coordinatorId));
        Assert.Single(await db.ChildAttendanceRecords.ToListAsync());
    }

    [Fact]
    public async Task AttendancePageAllowsOnlyChildcareCoordinators()
    {
        var member = await CreateUserInRoleAsync("member@example.test", "Member");
        var coordinator = await CreateUserInRoleAsync("page-coordinator@example.test", AttendanceModel.CoordinatorRole);

        await using var scope = _serviceProvider.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var service = scope.ServiceProvider.GetRequiredService<ChildAttendanceService>();

        var memberPage = CreatePage(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>(), users, service, member.Id);
        var denied = Assert.IsType<StatusCodeResult>(await memberPage.OnGetAsync());
        Assert.Equal(403, denied.StatusCode);

        var coordinatorPage = CreatePage(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>(), users, service, coordinator.Id);
        Assert.IsType<PageResult>(await coordinatorPage.OnGetAsync());
    }

    [Fact]
    public async Task MissingGuardianBlocksBothDirectionsAndPreservesOpenVisit()
    {
        await using var scope = _serviceProvider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<ChildAttendanceService>();
        var child = await RegisterChildAsync(db);
        await service.CheckInAsync(child.Id, _coordinatorId);
        child.GuardianMemberId = null;
        await db.SaveChangesAsync();
        Assert.Equal(AttendanceResult.GuardianRequired, await service.CheckInAsync(child.Id, _coordinatorId));
        Assert.Equal(AttendanceResult.GuardianRequired, await service.CheckOutAsync(child.Id,
            child.AuthorizedPickupPersons.Single().Id, _coordinatorId));
        Assert.Null((await db.ChildAttendanceRecords.SingleAsync()).CheckOutUtc);
    }

    [Fact]
    public async Task GuardianMustStillHaveACustomerLogin()
    {
        await using var scope = _serviceProvider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var child = await RegisterChildAsync(db);
        (await db.Members.SingleAsync()).IdentityUserId = null;
        await db.SaveChangesAsync();
        var service = scope.ServiceProvider.GetRequiredService<ChildAttendanceService>();
        Assert.Equal(AttendanceResult.GuardianRequired, await service.CheckInAsync(child.Id, _coordinatorId));
        Assert.Empty(await db.ChildAttendanceRecords.ToListAsync());
    }

    [Fact]
    public async Task ARepeatedFormCannotCloseANewerVisit()
    {
        await using var scope = _serviceProvider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var child = await RegisterChildAsync(db);
        var service = scope.ServiceProvider.GetRequiredService<ChildAttendanceService>();
        var pickup = child.AuthorizedPickupPersons.Single().Id;
        await service.CheckInAsync(child.Id, _coordinatorId);
        var first = (await db.ChildAttendanceRecords.SingleAsync()).Id;
        await service.CheckOutAsync(child.Id, pickup, _coordinatorId);
        await service.CheckInAsync(child.Id, _coordinatorId);
        Assert.Equal(AttendanceResult.StaleVisit,
            await service.CheckOutAsync(child.Id, pickup, _coordinatorId, expectedVisitId: first));
        Assert.Single(await db.ChildAttendanceRecords.Where(r => r.CheckOutUtc == null).ToListAsync());
    }

    [Fact]
    public async Task DuplicateNamesIgnoreCaseAndExtraSpacesWithinTheSameFamily()
    {
        await using var scope = _serviceProvider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await RegisterChildAsync(db);
        await Assert.ThrowsAsync<DbUpdateException>(() => RegisterChildAsync(db, " CASEY   rivera "));
    }

    private async Task<ApplicationUser> CreateUserInRoleAsync(string email, string role)
    {
        await using var scope = _serviceProvider.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        if (!await roles.RoleExistsAsync(role))
            Assert.True((await roles.CreateAsync(new IdentityRole(role))).Succeeded);

        var user = new ApplicationUser { UserName = email, Email = email, FullName = email };
        var createResult = await users.CreateAsync(user, "Password123!");
        Assert.True(createResult.Succeeded, string.Join("; ", createResult.Errors.Select(error => error.Description)));
        var roleResult = await users.AddToRoleAsync(user, role);
        Assert.True(roleResult.Succeeded, string.Join("; ", roleResult.Errors.Select(error => error.Description)));
        return user;
    }

    private static AttendanceModel CreatePage(
        ApplicationDbContext db,
        UserManager<ApplicationUser> users,
        ChildAttendanceService service,
        string userId)
    {
        var model = new AttendanceModel(db, users, service);
        var httpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, userId)],
                "test"))
        };
        model.PageContext = new PageContext(
            new ActionContext(httpContext, new RouteData(), new PageActionDescriptor()));
        return model;
    }

    private static async Task<ChildRegistration> RegisterChildAsync(
        ApplicationDbContext db,
        string childName = "Casey Rivera",
        string pickupName = "Jamie Rivera")
    {
        var child = new ChildRegistration
        {
            GuardianMemberId = (await db.Members.SingleAsync()).Id,
            NameKey = ChildRegistration.KeyFor(childName),
            FullName = childName,
            DateOfBirth = new DateOnly(2020, 4, 12),
            GuardianName = "Morgan Rivera",
            GuardianPhone = "555-0100",
            RegisteredUtc = DateTime.UtcNow,
            AuthorizedPickupPersons = [new AuthorizedPickupPerson { Name = pickupName }]
        };
        db.ChildRegistrations.Add(child);
        await db.SaveChangesAsync();
        return child;
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
