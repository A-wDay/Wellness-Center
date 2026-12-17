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
        Assert.True(await roleManager.RoleExistsAsync(StaffRoles.Desk));
    }

    [Fact]
    public async Task MembershipPurchaseWaitsForFrontDeskApprovalAndLinksPaymentToSubscription()
    {
        const string userId = "member-user";
        var (_, membershipId) = await CreateMemberAndMembershipAsync(userId);
        var service = CreatePaymentService();
        var startDate = new DateOnly(2026, 1, 31);

        var request = await service.RequestMembershipPurchaseAsync(
            userId,
            membershipId,
            startDate,
            "membership-request");
        Assert.Equal(PaymentOperationStatus.RequestSubmitted, request.Status);
        Assert.Equal(PaymentTransactionStatus.PendingReview, request.Transaction!.Status);
        Assert.Null(await new MembershipLifecycleService(_contextFactory)
            .GetCurrentSubscriptionAsync(userId, startDate));

        var frontDeskUserId = await CreateFrontDeskEmployeeAsync("front-desk-user");
        var paymentResult = await service.ReviewMembershipPurchaseAsync(
            request.Transaction.Id,
            frontDeskUserId,
            PaymentDecision.Approve,
            startDate);

        Assert.Equal(PaymentOperationStatus.Approved, paymentResult.Status);
        Assert.NotNull(paymentResult.Transaction!.ReceiptReference);
        Assert.NotNull(paymentResult.Transaction.MockPaymentReference);
        Assert.Equal(frontDeskUserId, paymentResult.Transaction.ProcessedByIdentityUserId);

        await using var verificationContext = await _contextFactory.CreateDbContextAsync();
        var subscription = await verificationContext.MembershipSubscriptions.SingleAsync();
        var payment = await verificationContext.PaymentTransactions.SingleAsync();
        Assert.Equal(startDate, subscription.StartDate);
        Assert.Equal(new DateOnly(2026, 2, 27), subscription.EndDate);
        Assert.Equal(MembershipSubscriptionStatus.Active, subscription.Status);
        Assert.Equal(PaymentTransactionStatus.Approved, payment.Status);
        Assert.Equal(payment.Id, subscription.PaymentTransactionId);
        Assert.Equal(40m, payment.Amount);
        Assert.Equal(membershipId, (await verificationContext.Members.SingleAsync()).MembershipId);
    }

    [Theory]
    [InlineData(PaymentDecision.Decline, PaymentTransactionStatus.Declined, PaymentOperationStatus.Declined)]
    [InlineData(PaymentDecision.Fail, PaymentTransactionStatus.Failed, PaymentOperationStatus.Failed)]
    [InlineData(PaymentDecision.Deny, PaymentTransactionStatus.Denied, PaymentOperationStatus.Denied)]
    public async Task UnsuccessfulFrontDeskDecisionLeavesMembershipInactive(
        PaymentDecision decision,
        PaymentTransactionStatus expectedStatus,
        PaymentOperationStatus expectedResult)
    {
        var userId = $"member-{decision.ToString().ToLowerInvariant()}";
        var (_, membershipId) = await CreateMemberAndMembershipAsync(userId);
        var service = CreatePaymentService();
        var date = new DateOnly(2026, 3, 1);
        var request = await service.RequestMembershipPurchaseAsync(
            userId,
            membershipId,
            date,
            $"request-{decision}");
        var frontDeskUserId = await CreateFrontDeskEmployeeAsync($"desk-{decision}");

        var result = await service.ReviewMembershipPurchaseAsync(
            request.Transaction!.Id,
            frontDeskUserId,
            decision,
            date);

        Assert.Equal(expectedResult, result.Status);
        Assert.Null(await new MembershipLifecycleService(_contextFactory)
            .GetCurrentSubscriptionAsync(userId, date));
        await using var verificationContext = await _contextFactory.CreateDbContextAsync();
        var payment = await verificationContext.PaymentTransactions.SingleAsync();
        var member = await verificationContext.Members.SingleAsync();
        Assert.Equal(expectedStatus, payment.Status);
        Assert.Null(payment.ReceiptReference);
        Assert.Null(member.MembershipId);
        Assert.Empty(await verificationContext.MembershipSubscriptions.ToListAsync());
    }

    [Fact]
    public async Task MembershipPurchaseReplayIsIdempotentAndMemberCanCancelPendingRequest()
    {
        const string userId = "replayed-member";
        var (_, membershipId) = await CreateMemberAndMembershipAsync(userId);
        var service = CreatePaymentService();
        var date = new DateOnly(2026, 4, 1);

        var first = await service.RequestMembershipPurchaseAsync(
            userId,
            membershipId,
            date,
            "same-request");
        var replay = await service.RequestMembershipPurchaseAsync(
            userId,
            membershipId,
            date,
            "same-request");
        var secondKey = await service.RequestMembershipPurchaseAsync(
            userId,
            membershipId,
            date,
            "duplicate-request");

        Assert.Equal(PaymentOperationStatus.RequestSubmitted, first.Status);
        Assert.Equal(PaymentOperationStatus.AlreadyPending, replay.Status);
        Assert.Equal(PaymentOperationStatus.AlreadyPending, secondKey.Status);
        Assert.Equal(first.Transaction!.Id, replay.Transaction!.Id);

        var cancellation = await service.CancelMembershipPurchaseAsync(userId, first.Transaction.Id);
        Assert.Equal(PaymentOperationStatus.Cancelled, cancellation.Status);
        Assert.Null(await new MembershipLifecycleService(_contextFactory)
            .GetCurrentSubscriptionAsync(userId, date));
        await using var verificationContext = await _contextFactory.CreateDbContextAsync();
        Assert.Single(await verificationContext.PaymentTransactions.ToListAsync());
        Assert.Empty(await verificationContext.MembershipSubscriptions.ToListAsync());
    }

    [Fact]
    public async Task OnlyAnActiveFrontDeskEmployeeCanProcessMembershipPayments()
    {
        const string userId = "member-authorization-test";
        var (_, membershipId) = await CreateMemberAndMembershipAsync(userId);
        var service = CreatePaymentService();
        var date = new DateOnly(2026, 5, 1);
        var request = await service.RequestMembershipPurchaseAsync(
            userId,
            membershipId,
            date,
            "authorization-request");
        var adminUserId = await CreateStaffEmployeeAsync("admin-user", StaffRoles.Admin, "Active");

        var result = await service.ReviewMembershipPurchaseAsync(
            request.Transaction!.Id,
            adminUserId,
            PaymentDecision.Approve,
            date);

        Assert.Equal(PaymentOperationStatus.NotAuthorized, result.Status);
        Assert.Null(await new MembershipLifecycleService(_contextFactory)
            .GetCurrentSubscriptionAsync(userId, date));
        await using var verificationContext = await _contextFactory.CreateDbContextAsync();
        Assert.Equal(
            PaymentTransactionStatus.PendingReview,
            (await verificationContext.PaymentTransactions.SingleAsync()).Status);
    }

    [Fact]
    public async Task ApprovingOutstandingAppointmentRecordsServicePaymentAndPreventsDuplicateCharge()
    {
        const string userId = "appointment-payment-member";
        var appointmentId = await CreateOutstandingAppointmentAsync(userId, "Unpaid");
        var frontDeskUserId = await CreateFrontDeskEmployeeAsync("appointment-front-desk");
        var service = CreatePaymentService();

        var first = await service.ProcessAppointmentPaymentAsync(
            appointmentId,
            frontDeskUserId,
            PaymentDecision.Approve,
            "appointment-payment-key");
        var replay = await service.ProcessAppointmentPaymentAsync(
            appointmentId,
            frontDeskUserId,
            PaymentDecision.Approve,
            "appointment-payment-key");

        Assert.Equal(PaymentOperationStatus.Approved, first.Status);
        Assert.Equal(PaymentOperationStatus.AlreadyProcessed, replay.Status);
        await using var verificationContext = await _contextFactory.CreateDbContextAsync();
        var appointment = await verificationContext.Appointments.SingleAsync();
        var payment = await verificationContext.PaymentTransactions.SingleAsync();
        Assert.Equal("Paid", appointment.PaymentStatus);
        Assert.Equal(15m, payment.Amount);
        Assert.Equal(PaymentTransactionStatus.Approved, payment.Status);
        Assert.Equal(appointment.Id, payment.AppointmentId);
        Assert.NotNull(payment.ReceiptReference);
    }

    [Fact]
    public async Task FailedAppointmentPaymentLeavesChargeOutstanding()
    {
        const string userId = "failed-appointment-member";
        var appointmentId = await CreateOutstandingAppointmentAsync(userId, "Outstanding");
        var frontDeskUserId = await CreateFrontDeskEmployeeAsync("failed-appointment-front-desk");
        var service = CreatePaymentService();

        var result = await service.ProcessAppointmentPaymentAsync(
            appointmentId,
            frontDeskUserId,
            PaymentDecision.Fail,
            "failed-appointment-key");

        Assert.Equal(PaymentOperationStatus.Failed, result.Status);
        await using var verificationContext = await _contextFactory.CreateDbContextAsync();
        Assert.Equal(
            "Outstanding",
            (await verificationContext.Appointments.SingleAsync()).PaymentStatus);
        Assert.Equal(
            PaymentTransactionStatus.Failed,
            (await verificationContext.PaymentTransactions.SingleAsync()).Status);
    }

    [Fact]
    public async Task PaidMembershipCanRenewAfterThePriorSubscriptionEnds()
    {
        const string userId = "returning-member";
        var (_, membershipId) = await CreateMemberAndMembershipAsync(userId);
        var frontDeskUserId = await CreateFrontDeskEmployeeAsync("renewal-front-desk");
        var service = CreatePaymentService();
        var january = new DateOnly(2026, 1, 31);
        var firstRequest = await service.RequestMembershipPurchaseAsync(
            userId, membershipId, january, "january-request");
        Assert.Equal(
            PaymentOperationStatus.Approved,
            (await service.ReviewMembershipPurchaseAsync(
                firstRequest.Transaction!.Id,
                frontDeskUserId,
                PaymentDecision.Approve,
                january)).Status);

        var february = new DateOnly(2026, 2, 28);
        var nextRequest = await service.RequestMembershipPurchaseAsync(
            userId, membershipId, february, "february-request");
        Assert.Equal(
            PaymentOperationStatus.Approved,
            (await service.ReviewMembershipPurchaseAsync(
                nextRequest.Transaction!.Id,
                frontDeskUserId,
                PaymentDecision.Approve,
                february)).Status);

        await using var verificationContext = await _contextFactory.CreateDbContextAsync();
        var subscriptions = await verificationContext.MembershipSubscriptions
            .OrderBy(subscription => subscription.StartDate)
            .ToListAsync();
        Assert.Equal(2, subscriptions.Count);
        Assert.Equal(MembershipSubscriptionStatus.Expired, subscriptions[0].Status);
        Assert.Equal(MembershipSubscriptionStatus.Active, subscriptions[1].Status);
        Assert.All(subscriptions, subscription => Assert.NotNull(subscription.PaymentTransactionId));
    }

    private PaymentProcessingService CreatePaymentService() =>
        new(_contextFactory, TimeProvider.System);

    private async Task<(int MemberId, int MembershipId)> CreateMemberAndMembershipAsync(string userId)
    {
        await using var dbContext = await _contextFactory.CreateDbContextAsync();
        var email = $"{userId}@example.test";
        var user = new ApplicationUser
        {
            Id = userId,
            UserName = email,
            NormalizedUserName = email.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            FullName = "Sample Member",
            SecurityStamp = "test-security-stamp"
        };
        var member = new Member
        {
            Name = user.FullName,
            Email = email,
            IdentityUser = user
        };
        var membership = new Membership
        {
            Name = $"Monthly Membership {userId}",
            Price = 40m,
            PriceUnit = "month",
            Description = "Test plan",
            IsActive = true
        };
        dbContext.Members.Add(member);
        dbContext.Memberships.Add(membership);
        await dbContext.SaveChangesAsync();
        return (member.Id, membership.Id);
    }

    private async Task<int> CreateOutstandingAppointmentAsync(string userId, string paymentStatus)
    {
        await using var dbContext = await _contextFactory.CreateDbContextAsync();
        var email = $"{userId}@example.test";
        var user = new ApplicationUser
        {
            Id = userId,
            UserName = email,
            NormalizedUserName = email.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            FullName = "Appointment Member",
            SecurityStamp = "test-security-stamp"
        };
        var member = new Member
        {
            Name = user.FullName,
            Email = email,
            IdentityUser = user
        };
        var employee = new Employee
        {
            Name = "Service Provider",
            Email = $"{userId}-provider@example.test",
            Role = StaffRoles.Specialist,
            Qualifications = "Test",
            Status = "Active"
        };
        var offering = new ServiceOffering
        {
            Name = $"Appointment service {userId}",
            Description = "Test service",
            Price = 15m,
            PriceUnit = "session",
            RequiresMembership = false,
            IncludedWithMembership = false,
            IsActive = true
        };
        var appointment = new Appointment
        {
            Member = member,
            Employee = employee,
            ServiceOffering = offering,
            StartsAt = new DateTime(2026, 6, 1, 9, 0, 0, DateTimeKind.Utc),
            EndsAt = new DateTime(2026, 6, 1, 10, 0, 0, DateTimeKind.Utc),
            Status = "Scheduled",
            PaymentStatus = paymentStatus
        };
        dbContext.Appointments.Add(appointment);
        await dbContext.SaveChangesAsync();
        return appointment.Id;
    }

    private Task<string> CreateFrontDeskEmployeeAsync(string userId) =>
        CreateStaffEmployeeAsync(userId, StaffRoles.Desk, "Active");

    private async Task<string> CreateStaffEmployeeAsync(string userId, string roleName, string status)
    {
        await using var dbContext = await _contextFactory.CreateDbContextAsync();
        var email = $"{userId}@example.test";
        var user = new ApplicationUser
        {
            Id = userId,
            UserName = email,
            NormalizedUserName = email.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            FullName = "Test Staff",
            SecurityStamp = "test-security-stamp"
        };
        var role = await dbContext.Roles.SingleOrDefaultAsync(existing => existing.Name == roleName);
        if (role is null)
        {
            role = new IdentityRole(roleName)
            {
                NormalizedName = roleName.ToUpperInvariant()
            };
            dbContext.Roles.Add(role);
        }

        dbContext.Users.Add(user);
        dbContext.Employees.Add(new Employee
        {
            IdentityUserId = userId,
            Name = user.FullName,
            Email = email,
            Role = roleName,
            Qualifications = "Test",
            Status = status
        });
        dbContext.UserRoles.Add(new IdentityUserRole<string>
        {
            UserId = userId,
            RoleId = role.Id
        });
        await dbContext.SaveChangesAsync();
        return userId;
    }
}
