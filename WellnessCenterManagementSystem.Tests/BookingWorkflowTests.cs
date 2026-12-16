using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WellnessCenterManagementSystem.Data;
using WellnessCenterManagementSystem.Models;
using WellnessCenterManagementSystem.Services;

namespace WellnessCenterManagementSystem.Tests;

public sealed class BookingWorkflowTests : IAsyncLifetime
{
    private SqliteConnection _connection = null!;
    private ServiceProvider _serviceProvider = null!;
    private IDbContextFactory<ApplicationDbContext> _contextFactory = null!;
    private AppointmentService _appointmentService = null!;
    private ClassRegistrationService _registrationService = null!;

    public async Task InitializeAsync()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        await _connection.OpenAsync();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContextFactory<ApplicationDbContext>(options => options.UseSqlite(_connection));
        _serviceProvider = services.BuildServiceProvider();

        await using var dbContext = await _serviceProvider
            .GetRequiredService<IDbContextFactory<ApplicationDbContext>>()
            .CreateDbContextAsync();
        await dbContext.Database.MigrateAsync();
        _contextFactory = _serviceProvider.GetRequiredService<IDbContextFactory<ApplicationDbContext>>();
        _appointmentService = new AppointmentService(_contextFactory, TimeProvider.System);
        _registrationService = new ClassRegistrationService(_contextFactory, TimeProvider.System);
    }

    public async Task DisposeAsync()
    {
        await _serviceProvider.DisposeAsync();
        await _connection.DisposeAsync();
    }

    [Fact]
    public async Task AppointmentBookingRejectsMemberAndEmployeeOverlaps()
    {
        var firstMemberId = await CreateMemberAsync("first-member");
        var secondMemberId = await CreateMemberAsync("second-member");
        var serviceId = await CreateServiceAsync();
        var firstEmployeeId = await CreateEmployeeAsync("first-instructor");
        var secondEmployeeId = await CreateEmployeeAsync("second-instructor");
        var startsAt = FutureStart();

        Assert.Equal(
            AppointmentBookingResult.Booked,
            await _appointmentService.BookAsync(
                "first-member",
                serviceId,
                firstEmployeeId,
                startsAt));
        Assert.Equal(
            AppointmentBookingResult.MemberConflict,
            await _appointmentService.BookAsync(
                "first-member",
                serviceId,
                secondEmployeeId,
                startsAt));
        Assert.Equal(
            AppointmentBookingResult.EmployeeConflict,
            await _appointmentService.BookAsync(
                "second-member",
                serviceId,
                firstEmployeeId,
                startsAt));

        await using var dbContext = await _contextFactory.CreateDbContextAsync();
        var appointment = await dbContext.Appointments.SingleAsync();
        Assert.Equal(firstMemberId, appointment.MemberId);
        Assert.Equal(startsAt.AddMinutes(60), appointment.EndsAt);
        Assert.Equal("NotProcessed", appointment.PaymentStatus);
        Assert.Equal(2, await dbContext.Members.CountAsync());
    }

    [Fact]
    public async Task AppointmentCancellationChecksOwnershipAndReleasesTheTime()
    {
        await CreateMemberAsync("owner");
        await CreateMemberAsync("other-member");
        var serviceId = await CreateServiceAsync();
        var employeeId = await CreateEmployeeAsync("instructor");
        var startsAt = FutureStart();

        Assert.Equal(
            AppointmentBookingResult.Booked,
            await _appointmentService.BookAsync("owner", serviceId, employeeId, startsAt));
        var appointmentId = await GetSingleAppointmentIdAsync();

        Assert.Equal(
            AppointmentCancellationResult.NotFoundOrNotOwned,
            await _appointmentService.CancelAsync("other-member", appointmentId));
        Assert.Equal(
            AppointmentCancellationResult.Cancelled,
            await _appointmentService.CancelAsync("owner", appointmentId));
        Assert.Equal(
            AppointmentBookingResult.Booked,
            await _appointmentService.BookAsync("owner", serviceId, employeeId, startsAt));

        await using var dbContext = await _contextFactory.CreateDbContextAsync();
        Assert.Equal(
            ["Cancelled", "Booked"],
            await dbContext.Appointments
                .OrderBy(appointment => appointment.Id)
                .Select(appointment => appointment.Status)
                .ToArrayAsync());
    }

    [Fact]
    public async Task AppointmentBookingRejectsAnInstructorClassConflict()
    {
        await CreateMemberAsync("member");
        var serviceId = await CreateServiceAsync();
        var employeeId = await CreateEmployeeAsync("instructor");
        var facilityId = await CreateFacilityAsync(capacity: 8);
        var startsAt = FutureStart();
        await CreateActivityAsync(
            employeeId,
            facilityId,
            capacity: 8,
            startsAt: startsAt);

        Assert.Equal(
            AppointmentBookingResult.EmployeeConflict,
            await _appointmentService.BookAsync("member", serviceId, employeeId, startsAt));
    }

    [Fact]
    public async Task AppointmentBookingRejectsPastTimesAndInactiveOptions()
    {
        await CreateMemberAsync("member");
        var activeServiceId = await CreateServiceAsync();
        var groupClassServiceId = await CreateServiceAsync(isAppointmentBookable: false);
        var inactiveServiceId = await CreateServiceAsync(isActive: false);
        var activeEmployeeId = await CreateEmployeeAsync("active-instructor");
        var inactiveEmployeeId = await CreateEmployeeAsync("inactive-instructor", isActive: false);
        var startsAt = FutureStart();

        Assert.Equal(
            AppointmentBookingResult.InvalidStartTime,
            await _appointmentService.BookAsync(
                "member",
                activeServiceId,
                activeEmployeeId,
                TimeProvider.System.GetLocalNow().DateTime.AddHours(-1)));
        Assert.Equal(
            AppointmentBookingResult.ServiceUnavailable,
            await _appointmentService.BookAsync(
                "member",
                inactiveServiceId,
                activeEmployeeId,
                startsAt));
        Assert.Equal(
            AppointmentBookingResult.ServiceUnavailable,
            await _appointmentService.BookAsync(
                "member",
                groupClassServiceId,
                activeEmployeeId,
                startsAt));
        Assert.Equal(
            AppointmentBookingResult.EmployeeUnavailable,
            await _appointmentService.BookAsync(
                "member",
                activeServiceId,
                inactiveEmployeeId,
                startsAt));
    }

    [Fact]
    public async Task MembershipRequiredAppointmentUsesSubscriptionDates()
    {
        var memberId = await CreateMemberAsync("member");
        var serviceId = await CreateServiceAsync(requiresMembership: true);
        var employeeId = await CreateEmployeeAsync("instructor");
        var startsAt = FutureStart();
        var appointmentDate = DateOnly.FromDateTime(startsAt);
        var membershipId = await CreateMembershipAsync();
        await CreateSubscriptionAsync(memberId, membershipId, appointmentDate.AddDays(1));

        Assert.Equal(
            AppointmentBookingResult.MembershipRequired,
            await _appointmentService.BookAsync("member", serviceId, employeeId, startsAt));

        await using (var dbContext = await _contextFactory.CreateDbContextAsync())
        {
            var subscription = await dbContext.MembershipSubscriptions.SingleAsync();
            subscription.StartDate = appointmentDate;
            subscription.EndDate = appointmentDate.AddMonths(1);
            await dbContext.SaveChangesAsync();
        }

        Assert.Equal(
            AppointmentBookingResult.Booked,
            await _appointmentService.BookAsync("member", serviceId, employeeId, startsAt));
        Assert.Equal(
            AppointmentBookingResult.InvalidStartTime,
            await _appointmentService.BookAsync(
                "member",
                serviceId,
                employeeId,
                TimeProvider.System.GetLocalNow().DateTime.AddHours(-1)));
    }

    [Fact]
    public async Task EventRegistrationEnforcesEligibilityCapacityOwnershipAndRebooking()
    {
        var firstMemberId = await CreateMemberAsync("first-member");
        var secondMemberId = await CreateMemberAsync("second-member");
        var thirdMemberId = await CreateMemberAsync("third-member");
        var employeeId = await CreateEmployeeAsync("instructor");
        var facilityId = await CreateFacilityAsync(capacity: 2);
        var activityId = await CreateActivityAsync(
            employeeId,
            facilityId,
            capacity: 2,
            requiresMembership: true);
        var membershipId = await CreateMembershipAsync();

        Assert.Equal(
            ClassRegistrationResult.MembershipRequired,
            await _registrationService.RegisterAsync("first-member", activityId));

        await CreateSubscriptionAsync(firstMemberId, membershipId, DateOnly.FromDateTime(FutureStart()));
        Assert.Equal(
            ClassRegistrationResult.Registered,
            await _registrationService.RegisterAsync("first-member", activityId));
        Assert.Equal(
            ClassRegistrationResult.AlreadyRegistered,
            await _registrationService.RegisterAsync("first-member", activityId));

        var firstRegistration = await GetSingleRegistrationIdAsync();
        Assert.Equal(
            ClassRegistrationCancellationResult.NotFoundOrNotOwned,
            await _registrationService.CancelAsync("second-member", firstRegistration));
        Assert.Equal(
            ClassRegistrationCancellationResult.Cancelled,
            await _registrationService.CancelAsync("first-member", firstRegistration));

        await CreateSubscriptionAsync(secondMemberId, membershipId, DateOnly.FromDateTime(FutureStart()));
        await CreateSubscriptionAsync(thirdMemberId, membershipId, DateOnly.FromDateTime(FutureStart()));
        Assert.Equal(
            ClassRegistrationResult.Registered,
            await _registrationService.RegisterAsync("second-member", activityId));
        Assert.Equal(
            ClassRegistrationResult.Registered,
            await _registrationService.RegisterAsync("first-member", activityId));
        Assert.Equal(
            ClassRegistrationResult.Full,
            await _registrationService.RegisterAsync("third-member", activityId));

        var listing = await _registrationService.GetUpcomingAsync("first-member");
        var activity = Assert.Single(listing);
        Assert.Equal(2, activity.RegistrationCount);
        Assert.Equal(0, activity.RemainingCapacity);
        Assert.NotNull(activity.RegistrationId);
        Assert.True(activity.HasRequiredMembership);

        await using var dbContext = await _contextFactory.CreateDbContextAsync();
        Assert.Equal(3, await dbContext.ClassRegistrations.CountAsync());
        Assert.Equal(
            2,
            await dbContext.ClassRegistrations.CountAsync(
                registration => registration.Status == "Registered"));
    }

    [Fact]
    public async Task UnlinkedAccountCannotBookOrRegister()
    {
        var serviceId = await CreateServiceAsync();
        var employeeId = await CreateEmployeeAsync("instructor");
        var facilityId = await CreateFacilityAsync(capacity: 2);
        var activityId = await CreateActivityAsync(employeeId, facilityId, capacity: 2);

        Assert.Equal(
            AppointmentBookingResult.AccountNotLinked,
            await _appointmentService.BookAsync(
                "unlinked-account",
                serviceId,
                employeeId,
                FutureStart()));
        Assert.Equal(
            ClassRegistrationResult.AccountNotLinked,
            await _registrationService.RegisterAsync("unlinked-account", activityId));
    }

    private async Task<int> CreateMemberAsync(string identityUserId)
    {
        await using var dbContext = await _contextFactory.CreateDbContextAsync();
        var user = new ApplicationUser
        {
            Id = identityUserId,
            UserName = $"{identityUserId}@example.test",
            NormalizedUserName = $"{identityUserId.ToUpperInvariant()}@EXAMPLE.TEST",
            Email = $"{identityUserId}@example.test",
            NormalizedEmail = $"{identityUserId.ToUpperInvariant()}@EXAMPLE.TEST",
            FullName = identityUserId,
            SecurityStamp = $"security-{identityUserId}"
        };
        var member = new Member
        {
            Name = identityUserId,
            Email = user.Email!,
            IdentityUser = user,
            IdentityUserId = user.Id
        };
        dbContext.Members.Add(member);
        await dbContext.SaveChangesAsync();
        return member.Id;
    }

    private async Task<int> CreateServiceAsync(
        bool requiresMembership = false,
        bool isActive = true,
        bool isAppointmentBookable = true)
    {
        await using var dbContext = await _contextFactory.CreateDbContextAsync();
        var service = new ServiceOffering
        {
            Name = $"Test service {Guid.NewGuid():N}",
            Description = "A bookable test service",
            Price = 20m,
            PriceUnit = "session",
            DurationMinutes = 60,
            RequiresMembership = requiresMembership,
            IncludedWithMembership = false,
            IsAppointmentBookable = isAppointmentBookable,
            IsActive = isActive
        };
        dbContext.ServiceOfferings.Add(service);
        await dbContext.SaveChangesAsync();
        return service.Id;
    }

    private async Task<int> CreateEmployeeAsync(string name, bool isActive = true)
    {
        await using var dbContext = await _contextFactory.CreateDbContextAsync();
        var employee = new Employee
        {
            Name = name,
            Email = $"{name}@example.test",
            Role = "Instructor",
            Qualifications = "General fitness instruction",
            Status = isActive ? "Active" : "Inactive"
        };
        dbContext.Employees.Add(employee);
        await dbContext.SaveChangesAsync();
        return employee.Id;
    }

    private async Task<int> CreateFacilityAsync(int capacity)
    {
        await using var dbContext = await _contextFactory.CreateDbContextAsync();
        var facility = new Facility
        {
            Name = $"Test room {Guid.NewGuid():N}",
            Capacity = capacity,
            Availability = "Test schedule"
        };
        dbContext.Facilities.Add(facility);
        await dbContext.SaveChangesAsync();
        return facility.Id;
    }

    private async Task<int> CreateActivityAsync(
        int employeeId,
        int facilityId,
        int capacity,
        bool requiresMembership = false,
        DateTime? startsAt = null)
    {
        var activityStartsAt = startsAt ?? FutureStart().AddDays(2);
        await using var dbContext = await _contextFactory.CreateDbContextAsync();
        var activity = new ClassOrEvent
        {
            Name = $"Test activity {Guid.NewGuid():N}",
            ActivityType = "Group Fitness",
            EmployeeId = employeeId,
            FacilityId = facilityId,
            StartsAt = activityStartsAt,
            EndsAt = activityStartsAt.AddHours(1),
            Capacity = capacity,
            Status = "Scheduled",
            RequiresMembership = requiresMembership
        };
        dbContext.ClassOrEvents.Add(activity);
        await dbContext.SaveChangesAsync();
        return activity.Id;
    }

    private async Task<int> CreateMembershipAsync()
    {
        await using var dbContext = await _contextFactory.CreateDbContextAsync();
        var membership = new Membership
        {
            Name = $"Test membership {Guid.NewGuid():N}",
            Price = 40m,
            PriceUnit = "month",
            Description = "Test membership",
            IsActive = true
        };
        dbContext.Memberships.Add(membership);
        await dbContext.SaveChangesAsync();
        return membership.Id;
    }

    private async Task CreateSubscriptionAsync(int memberId, int membershipId, DateOnly startDate)
    {
        await using var dbContext = await _contextFactory.CreateDbContextAsync();
        dbContext.MembershipSubscriptions.Add(new MembershipSubscription
        {
            MemberId = memberId,
            MembershipId = membershipId,
            StartDate = startDate,
            EndDate = startDate.AddMonths(1),
            Status = MembershipSubscriptionStatus.Active
        });
        await dbContext.SaveChangesAsync();
    }

    private async Task<int> GetSingleAppointmentIdAsync()
    {
        await using var dbContext = await _contextFactory.CreateDbContextAsync();
        return await dbContext.Appointments.Select(appointment => appointment.Id).SingleAsync();
    }

    private async Task<int> GetSingleRegistrationIdAsync()
    {
        await using var dbContext = await _contextFactory.CreateDbContextAsync();
        return await dbContext.ClassRegistrations
            .Where(registration => registration.Status == "Registered")
            .Select(registration => registration.Id)
            .SingleAsync();
    }

    private static DateTime FutureStart() =>
        TimeProvider.System.GetLocalNow().DateTime.Date.AddDays(3).AddHours(10);
}
