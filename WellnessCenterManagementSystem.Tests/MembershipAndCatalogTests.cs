using System.ComponentModel.DataAnnotations;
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
        services.AddScoped<MemberProfileService>();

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
            await using var existingCatalog = await scope.ServiceProvider
                .GetRequiredService<IDbContextFactory<ApplicationDbContext>>()
                .CreateDbContextAsync();
            existingCatalog.ServiceOfferings.AddRange(
                new ServiceOffering
                {
                    Name = "Yoga",
                    Description = "Group fitness session included with an active monthly membership; non-members may attend at the drop-in price.",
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
                    Description = "Group fitness class included with an active monthly membership; non-members may attend at the drop-in price.",
                    Price = 15m,
                    PriceUnit = "class",
                    DurationMinutes = 60,
                    OperatingHours = "Monday-Saturday, 9 AM-6 PM",
                    IncludedWithMembership = true,
                    IsActive = true
                });
            await existingCatalog.SaveChangesAsync();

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
        Assert.Equal(
            new[]
            {
                "Childcare Events", "Fitness Counseling", "Gym Access", "Gymnasiums", "Massage Therapy",
                "Nutrition Counseling", "Personal Training", "Physical Therapy", "Pilates", "Sauna",
                "Strength Training", "Swimming Lessons", "Yoga"
            },
            services.Select(offering => offering.Name));

        var offerings = services.ToDictionary(offering => offering.Name);
        AssertSeededOffering(offerings["Strength Training"], 15m, "session", null, "30-60 minutes",
            "Monday-Friday, 6 AM-8 PM", "Guided exercise sessions using weights, and other equipment to improve muscle strength.");
        AssertSeededOffering(offerings["Personal Training"], 30m, "session", null, "1-2 Hours",
            "Monday-Saturday 6 AM-8 PM", "One on one fitness session with a trainer who creates personalized workout plans based on fitness goals.");
        AssertSeededOffering(offerings["Swimming Lessons"], 25m, "session", null, "30-60 minutes",
            "Monday-Saturday, 9 AM-6 PM", "Swimming instructions for beginners and experienced swimmers.");
        AssertSeededOffering(offerings["Yoga"], 10m, "session", 60, null,
            "Monday-Saturday, 9 AM-6 PM",
            "Group fitness session included with an active monthly membership; non-members may attend at the drop-in price.",
            included: true);
        AssertSeededOffering(offerings["Pilates"], 15m, "class", 60, null,
            "Monday-Saturday, 9 AM-6 PM",
            "Group fitness class included with an active monthly membership; non-members may attend at the drop-in price.",
            included: true);
        AssertSeededOffering(offerings["Gymnasiums"], 0m, "Free with membership", null, null,
            "Monday-Friday, 6 AM-8 PM", "Provides access to indoor facilities and equipment for recreational activities and workouts.",
            requiresMembership: true, included: true);
        AssertSeededOffering(offerings["Childcare Events"], 10m, "child", null, "1-2 Hours",
            "Select days", "Supervised childcare activities that allow parents to participate in wellness center services.");
        AssertSeededOffering(offerings["Nutrition Counseling"], 30m, "session", null, "30-60 Minutes",
            "Monday-Saturday, 9 AM-6 PM", "Individual consultations with a nutrition professional to develop meal plans and healthy eating habits.");
        AssertSeededOffering(offerings["Fitness Counseling"], 30m, "session", null, "30-60 Minutes",
            "Monday-Saturday, 9 AM-6 PM", "Consultations that evaluate fitness levels and help individuals establish exercise routines and realistic fitness goals.");
        AssertSeededOffering(offerings["Physical Therapy"], 75m, "session", null, "60-90 Minutes",
            "Monday-Saturday, 9 AM-6 PM", "Rehabilitation services provided by a licensed physical therapist to help individuals recover from injuries.");
        AssertSeededOffering(offerings["Massage Therapy"], 40m, "session", null, "30-60 Minutes",
            "Monday-Saturday, 9 AM-6 PM", "Professional massage services to reduce muscle tension and improve recovery after physical activity.");
        AssertSeededOffering(offerings["Sauna"], 0m, "Free with membership", null, null,
            "Monday-Saturday, 9 AM-6 PM", "Provides access to saunas to promote relaxation and help relieve muscle tension.",
            requiresMembership: true, included: true);
        AssertSeededOffering(offerings["Gym Access"], 0m, "Free with membership", null, null,
            "Monday-Friday, 6 AM-8 PM", "Provides a fully equipped gym area containing treadmills, weight machines, free weights, and other workout equipment.",
            requiresMembership: true, included: true);

        await using var roleScope = _serviceProvider.CreateAsyncScope();
        var roleManager = roleScope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        Assert.True(await roleManager.RoleExistsAsync("Member"));
        Assert.True(await roleManager.RoleExistsAsync("Employee"));
    }

    [Fact]
    public async Task PhoneMigrationPreservesExistingMemberRows()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(connection)
            .Options;

        await using (var dbContext = new ApplicationDbContext(options))
        {
            await dbContext.Database.MigrateAsync("20261216011323_InitialCreate");
            await dbContext.Database.ExecuteSqlInterpolatedAsync(
                $"INSERT INTO Members (Name, Email, IdentityUserId, MembershipId) VALUES ('Existing Member', 'existing@example.test', NULL, NULL)");
            await dbContext.Database.MigrateAsync();
        }

        await using var verificationContext = new ApplicationDbContext(options);
        var existingMember = await verificationContext.Members.SingleAsync();
        Assert.Equal("Existing Member", existingMember.Name);
        Assert.Equal("existing@example.test", existingMember.Email);
        Assert.Null(existingMember.PhoneNumber);
    }

    [Fact]
    public void MemberProfileInputRejectsInvalidRequiredFieldsAndPhone()
    {
        var input = new WellnessCenterManagementSystem.Pages.Account.ProfileModel.InputModel
        {
            Name = "A",
            Email = "not-an-email",
            PhoneNumber = "not a phone"
        };
        var validationResults = new List<ValidationResult>();
        var isValid = Validator.TryValidateObject(
            input,
            new ValidationContext(input),
            validationResults,
            validateAllProperties: true);

        Assert.False(isValid);
        Assert.Contains(validationResults, result => result.MemberNames.Contains(nameof(input.Name)));
        Assert.Contains(validationResults, result => result.MemberNames.Contains(nameof(input.Email)));
        Assert.Contains(validationResults, result => result.MemberNames.Contains(nameof(input.PhoneNumber)));
    }

    [Fact]
    public async Task MemberProfileUpdatesOnlyItsLinkedMemberAndKeepsIdentityFieldsInSync()
    {
        await using var scope = _serviceProvider.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<DatabaseInitializer>().InitializeAsync();
        var first = await CreateMemberAsync(scope.ServiceProvider, "First Member", "first@example.test");
        var second = await CreateMemberAsync(scope.ServiceProvider, "Second Member", "second@example.test");

        var service = scope.ServiceProvider.GetRequiredService<MemberProfileService>();
        var result = await service.UpdateAsync(
            first.Id,
            "Updated Member",
            "updated@example.test",
            "+1 555 010 0200");

        Assert.Equal(MemberProfileUpdateResult.Updated, result);
        await using var verificationContext = await _contextFactory.CreateDbContextAsync();
        var updatedUser = await verificationContext.Users.SingleAsync(user => user.Id == first.Id);
        var updatedMember = await verificationContext.Members.SingleAsync(member => member.IdentityUserId == first.Id);
        var untouchedUser = await verificationContext.Users.SingleAsync(user => user.Id == second.Id);
        var untouchedMember = await verificationContext.Members.SingleAsync(member => member.IdentityUserId == second.Id);
        Assert.Equal("updated@example.test", updatedUser.Email);
        Assert.Equal("updated@example.test", updatedUser.UserName);
        Assert.Equal("Updated Member", updatedUser.FullName);
        Assert.Equal("+1 555 010 0200", updatedUser.PhoneNumber);
        Assert.Equal("updated@example.test", updatedMember.Email);
        Assert.Equal("Updated Member", updatedMember.Name);
        Assert.Equal("+1 555 010 0200", updatedMember.PhoneNumber);
        Assert.Equal("second@example.test", untouchedUser.Email);
        Assert.Equal("Second Member", untouchedMember.Name);
    }

    [Fact]
    public async Task MemberProfileRejectsDuplicateEmailAndEmployeeAccounts()
    {
        await using var scope = _serviceProvider.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<DatabaseInitializer>().InitializeAsync();
        var first = await CreateMemberAsync(scope.ServiceProvider, "First Member", "first@example.test");
        await CreateMemberAsync(scope.ServiceProvider, "Second Member", "second@example.test");

        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var employee = new ApplicationUser
        {
            UserName = "employee@example.test",
            Email = "employee@example.test",
            FullName = "Test Employee"
        };
        Assert.True((await userManager.CreateAsync(employee, "Wellness123!")).Succeeded);
        Assert.True((await userManager.AddToRoleAsync(employee, "Employee")).Succeeded);

        var service = scope.ServiceProvider.GetRequiredService<MemberProfileService>();
        var duplicateResult = await service.UpdateAsync(
            first.Id,
            "Changed Name",
            "second@example.test",
            null);
        var employeeResult = await service.UpdateAsync(
            employee.Id,
            "Changed Employee",
            "changed-employee@example.test",
            null);

        Assert.Equal(MemberProfileUpdateResult.EmailAlreadyInUse, duplicateResult);
        Assert.Equal(MemberProfileUpdateResult.NotMember, employeeResult);
        await using var verificationContext = await _contextFactory.CreateDbContextAsync();
        var unchangedUser = await verificationContext.Users.SingleAsync(user => user.Id == first.Id);
        var unchangedMember = await verificationContext.Members.SingleAsync(member => member.IdentityUserId == first.Id);
        Assert.Equal("first@example.test", unchangedUser.Email);
        Assert.Equal("First Member", unchangedMember.Name);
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

    private static async Task<ApplicationUser> CreateMemberAsync(
        IServiceProvider services,
        string name,
        string email)
    {
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FullName = name
        };
        Assert.True((await userManager.CreateAsync(user, "Wellness123!")).Succeeded);
        Assert.True((await userManager.AddToRoleAsync(user, "Member")).Succeeded);

        var dbContext = services.GetRequiredService<ApplicationDbContext>();
        dbContext.Members.Add(new Member
        {
            Name = name,
            Email = email,
            IdentityUserId = user.Id
        });
        await dbContext.SaveChangesAsync();
        return user;
    }

    private static void AssertSeededOffering(
        ServiceOffering offering,
        decimal price,
        string priceUnit,
        int? durationMinutes,
        string? durationRange,
        string operatingHours,
        string description,
        bool requiresMembership = false,
        bool included = false)
    {
        Assert.Equal(price, offering.Price);
        Assert.Equal(priceUnit, offering.PriceUnit);
        Assert.Equal(durationMinutes, offering.DurationMinutes);
        Assert.Equal(durationRange, offering.DurationRange);
        Assert.Equal(operatingHours, offering.OperatingHours);
        Assert.Equal(description, offering.Description);
        Assert.Equal(requiresMembership, offering.RequiresMembership);
        Assert.Equal(included, offering.IncludedWithMembership);
        Assert.True(offering.IsActive);
    }
}
