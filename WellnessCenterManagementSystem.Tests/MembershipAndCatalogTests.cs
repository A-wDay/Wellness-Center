using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WellnessCenterManagementSystem.Data;
using WellnessCenterManagementSystem.Models;
using WellnessCenterManagementSystem.Services;

namespace WellnessCenterManagementSystem.Tests;

public sealed class MembershipAndCatalogTests : IAsyncLifetime
{
    private SqliteConnection _connection = null!;
    private ServiceProvider _serviceProvider = null!;
    private IDbContextFactory<ApplicationDbContext> _contextFactory = null!;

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
        services.AddScoped<DatabaseInitializer>();

        _serviceProvider = services.BuildServiceProvider();
        await using var scope = _serviceProvider.CreateAsyncScope();
        await using var dbContext = await scope.ServiceProvider
            .GetRequiredService<IDbContextFactory<ApplicationDbContext>>()
            .CreateDbContextAsync();
        await dbContext.Database.MigrateAsync();
        _contextFactory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<ApplicationDbContext>>();
    }

    public async Task DisposeAsync()
    {
        await _serviceProvider.DisposeAsync();
        await _connection.DisposeAsync();
    }

    [Fact]
    public async Task InitializerAppliesMigrationAndSeedsCatalogOnlyOnce()
    {
        await using (var scope = _serviceProvider.CreateAsyncScope())
        {
            var initializer = scope.ServiceProvider.GetRequiredService<DatabaseInitializer>();
            await initializer.InitializeAsync();
            await initializer.InitializeAsync();
        }

        await using var dbContext = await _contextFactory.CreateDbContextAsync();
        var membership = await dbContext.Memberships.SingleAsync();
        var services = await dbContext.ServiceOfferings.OrderBy(offering => offering.Name).ToListAsync();

        Assert.Equal("Monthly Membership", membership.Name);
        Assert.Equal(40m, membership.Price);
        Assert.Equal("month", membership.PriceUnit);
        Assert.Collection(
            services,
            pilates =>
            {
                Assert.Equal("Pilates", pilates.Name);
                Assert.Equal(15m, pilates.Price);
                Assert.Equal("class", pilates.PriceUnit);
                Assert.Equal(60, pilates.DurationMinutes);
                Assert.Equal("Monday-Saturday, 9 AM-6 PM", pilates.OperatingHours);
                Assert.True(pilates.IncludedWithMembership);
            },
            yoga =>
            {
                Assert.Equal("Yoga", yoga.Name);
                Assert.Equal(10m, yoga.Price);
                Assert.Equal("session", yoga.PriceUnit);
                Assert.Equal(60, yoga.DurationMinutes);
                Assert.Equal("Monday-Saturday, 9 AM-6 PM", yoga.OperatingHours);
                Assert.True(yoga.IncludedWithMembership);
            });

        await using var roleScope = _serviceProvider.CreateAsyncScope();
        var roleManager = roleScope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        Assert.True(await roleManager.RoleExistsAsync("Member"));
    }

    [Fact]
    public async Task ActivationCreatesDatedRecordAndRejectsDuplicateActiveActivation()
    {
        const string userId = "member-user";
        int memberId;
        int membershipId;
        await using (var dbContext = await _contextFactory.CreateDbContextAsync())
        {
            var user = new ApplicationUser
            {
                Id = userId,
                UserName = "member@example.test",
                NormalizedUserName = "MEMBER@EXAMPLE.TEST",
                Email = "member@example.test",
                NormalizedEmail = "MEMBER@EXAMPLE.TEST",
                FullName = "Sample Member",
                SecurityStamp = "test-security-stamp"
            };
            dbContext.Users.Add(user);
            var member = new Member
            {
                Name = user.FullName,
                Email = user.Email!,
                IdentityUserId = user.Id
            };
            var membership = new Membership
            {
                Name = "Monthly Membership",
                Price = 40m,
                PriceUnit = "month",
                Description = "Test plan",
                IsActive = true
            };
            dbContext.Members.Add(member);
            dbContext.Memberships.Add(membership);
            await dbContext.SaveChangesAsync();
            memberId = member.Id;
            membershipId = membership.Id;
        }

        var service = new MembershipLifecycleService(_contextFactory);
        var startDate = new DateOnly(2026, 1, 31);

        var firstResult = await service.ActivateAsync(userId, membershipId, startDate);
        var duplicateResult = await service.ActivateAsync(userId, membershipId, startDate.AddDays(1));

        Assert.Equal(MembershipActivationResult.Activated, firstResult);
        Assert.Equal(MembershipActivationResult.AlreadyActive, duplicateResult);

        await using var verificationContext = await _contextFactory.CreateDbContextAsync();
        var subscription = await verificationContext.MembershipSubscriptions.SingleAsync();
        Assert.Equal(memberId, subscription.MemberId);
        Assert.Equal(startDate, subscription.StartDate);
        Assert.Equal(new DateOnly(2026, 2, 27), subscription.EndDate);
        Assert.Equal(MembershipSubscriptionStatus.Active, subscription.Status);
        Assert.Equal(membershipId, (await verificationContext.Members.SingleAsync()).MembershipId);
    }

    [Fact]
    public async Task ActivationExpiresThePriorRecordBeforeStartingTheNextMonth()
    {
        const string userId = "returning-member";
        int membershipId;
        await using (var dbContext = await _contextFactory.CreateDbContextAsync())
        {
            var user = new ApplicationUser
            {
                Id = userId,
                UserName = "returning@example.test",
                NormalizedUserName = "RETURNING@EXAMPLE.TEST",
                Email = "returning@example.test",
                NormalizedEmail = "RETURNING@EXAMPLE.TEST",
                FullName = "Returning Member",
                SecurityStamp = "test-security-stamp"
            };
            var member = new Member
            {
                Name = user.FullName,
                Email = user.Email!,
                IdentityUser = user
            };
            var membership = new Membership
            {
                Name = "Monthly Membership",
                Price = 40m,
                PriceUnit = "month",
                Description = "Test plan",
                IsActive = true
            };
            dbContext.Members.Add(member);
            dbContext.Memberships.Add(membership);
            await dbContext.SaveChangesAsync();
            membershipId = membership.Id;
        }

        var service = new MembershipLifecycleService(_contextFactory);
        Assert.Equal(
            MembershipActivationResult.Activated,
            await service.ActivateAsync(userId, membershipId, new DateOnly(2026, 1, 31)));
        Assert.Equal(
            MembershipActivationResult.Activated,
            await service.ActivateAsync(userId, membershipId, new DateOnly(2026, 2, 28)));

        await using var verificationContext = await _contextFactory.CreateDbContextAsync();
        var subscriptions = await verificationContext.MembershipSubscriptions
            .OrderBy(subscription => subscription.StartDate)
            .ToListAsync();
        Assert.Equal(2, subscriptions.Count);
        Assert.Equal(MembershipSubscriptionStatus.Expired, subscriptions[0].Status);
        Assert.Equal(MembershipSubscriptionStatus.Active, subscriptions[1].Status);
    }
}
