using Microsoft.EntityFrameworkCore;
using WellnessCenterManagementSystem.Data;
using WellnessCenterManagementSystem.Models;

namespace WellnessCenterManagementSystem.Services;

public enum PaymentOperationStatus
{
    RequestSubmitted,
    AlreadyPending,
    AnotherPurchasePending,
    AlreadyActive,
    AccountNotLinked,
    PlanUnavailable,
    NotAuthorized,
    NotFound,
    ChargeUnavailable,
    Approved,
    Declined,
    Failed,
    Denied,
    Cancelled,
    AlreadyProcessed,
    IdempotencyConflict
}

public sealed record PaymentOperationResult(
    PaymentOperationStatus Status,
    PaymentTransaction? Transaction = null,
    MembershipSubscription? Subscription = null);

public sealed class PaymentProcessingService(
    IDbContextFactory<ApplicationDbContext> contextFactory,
    TimeProvider timeProvider)
{
    public async Task<IReadOnlyList<PaymentTransaction>> GetPendingMembershipPurchasesAsync(
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await dbContext.PaymentTransactions
            .AsNoTracking()
            .Include(payment => payment.Member)
            .Include(payment => payment.Membership)
            .Where(payment =>
                payment.MembershipId != null &&
                payment.Status == PaymentTransactionStatus.PendingReview)
            .OrderBy(payment => payment.CreatedUtc)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Appointment>> GetOutstandingAppointmentsAsync(
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await dbContext.Appointments
            .AsNoTracking()
            .Include(appointment => appointment.Member)
            .Include(appointment => appointment.ServiceOffering)
            .Include(appointment => appointment.Employee)
            .Where(appointment =>
                appointment.PaymentStatus == "Unpaid" ||
                appointment.PaymentStatus == "Outstanding")
            .OrderBy(appointment => appointment.StartsAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<PaymentTransaction?> GetPendingMembershipPurchaseAsync(
        string identityUserId,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await dbContext.PaymentTransactions
            .AsNoTracking()
            .Include(payment => payment.Membership)
            .Where(payment =>
                payment.Member.IdentityUserId == identityUserId &&
                payment.MembershipId != null &&
                payment.Status == PaymentTransactionStatus.PendingReview)
            .OrderByDescending(payment => payment.CreatedUtc)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<PaymentTransaction>> GetMemberPaymentHistoryAsync(
        string identityUserId,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await dbContext.PaymentTransactions
            .AsNoTracking()
            .Include(payment => payment.Membership)
            .Include(payment => payment.Appointment)
                .ThenInclude(appointment => appointment!.ServiceOffering)
            .Where(payment => payment.Member.IdentityUserId == identityUserId)
            .OrderByDescending(payment => payment.CreatedUtc)
            .ToListAsync(cancellationToken);
    }

    public async Task<PaymentOperationResult> RequestMembershipPurchaseAsync(
        string identityUserId,
        int membershipId,
        DateOnly today,
        string idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        ValidateIdempotencyKey(idempotencyKey);

        await using var dbContext = await contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        var existingRequest = await dbContext.PaymentTransactions
            .Include(payment => payment.Member)
            .Include(payment => payment.Membership)
            .Include(payment => payment.Subscription)
                .ThenInclude(subscription => subscription!.Membership)
            .SingleOrDefaultAsync(payment => payment.IdempotencyKey == idempotencyKey, cancellationToken);
        if (existingRequest is not null)
        {
            if (existingRequest.Member.IdentityUserId != identityUserId ||
                existingRequest.MembershipId != membershipId)
            {
                return new PaymentOperationResult(PaymentOperationStatus.IdempotencyConflict);
            }

            return ToExistingOperation(existingRequest);
        }

        var member = await dbContext.Members
            .SingleOrDefaultAsync(
                profile => profile.IdentityUserId == identityUserId,
                cancellationToken);
        if (member is null)
        {
            return new PaymentOperationResult(PaymentOperationStatus.AccountNotLinked);
        }

        var membership = await dbContext.Memberships
            .SingleOrDefaultAsync(
                plan => plan.Id == membershipId && plan.IsActive,
                cancellationToken);
        if (membership is null)
        {
            return new PaymentOperationResult(PaymentOperationStatus.PlanUnavailable);
        }

        var currentSubscription = await dbContext.MembershipSubscriptions
            .Include(subscription => subscription.Membership)
            .Where(subscription =>
                subscription.MemberId == member.Id &&
                subscription.Status == MembershipSubscriptionStatus.Active &&
                subscription.StartDate <= today &&
                subscription.EndDate >= today)
            .OrderByDescending(subscription => subscription.StartDate)
            .FirstOrDefaultAsync(cancellationToken);
        if (currentSubscription is not null)
        {
            return new PaymentOperationResult(
                PaymentOperationStatus.AlreadyActive,
                Subscription: currentSubscription);
        }

        var pendingRequest = await dbContext.PaymentTransactions
            .Include(payment => payment.Membership)
            .SingleOrDefaultAsync(
                payment => payment.MemberId == member.Id &&
                           payment.MembershipId != null &&
                           payment.Status == PaymentTransactionStatus.PendingReview,
                cancellationToken);
        if (pendingRequest is not null)
        {
            return new PaymentOperationResult(
                pendingRequest.MembershipId == membershipId
                    ? PaymentOperationStatus.AlreadyPending
                    : PaymentOperationStatus.AnotherPurchasePending,
                pendingRequest);
        }

        var payment = new PaymentTransaction
        {
            MemberId = member.Id,
            MembershipId = membership.Id,
            Amount = membership.Price,
            Purpose = $"Membership purchase: {membership.Name}",
            Status = PaymentTransactionStatus.PendingReview,
            IdempotencyKey = idempotencyKey,
            CreatedUtc = timeProvider.GetUtcNow().UtcDateTime
        };
        dbContext.PaymentTransactions.Add(payment);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync(cancellationToken);
            dbContext.ChangeTracker.Clear();
            var replayedRequest = await dbContext.PaymentTransactions
                .Include(existing => existing.Member)
                .Include(existing => existing.Membership)
                .Include(existing => existing.Subscription)
                    .ThenInclude(subscription => subscription!.Membership)
                .SingleOrDefaultAsync(
                    existing => existing.IdempotencyKey == idempotencyKey,
                    cancellationToken);
            if (replayedRequest is not null)
            {
                if (replayedRequest.Member.IdentityUserId != identityUserId ||
                    replayedRequest.MembershipId != membershipId)
                {
                    return new PaymentOperationResult(PaymentOperationStatus.IdempotencyConflict);
                }

                return ToExistingOperation(replayedRequest);
            }

            var currentPending = await dbContext.PaymentTransactions
                .Include(existing => existing.Membership)
                .SingleOrDefaultAsync(
                    existing => existing.Member.IdentityUserId == identityUserId &&
                                existing.MembershipId != null &&
                                existing.Status == PaymentTransactionStatus.PendingReview,
                    cancellationToken);
            if (currentPending is not null)
            {
                return new PaymentOperationResult(
                    currentPending.MembershipId == membershipId
                        ? PaymentOperationStatus.AlreadyPending
                        : PaymentOperationStatus.AnotherPurchasePending,
                    currentPending);
            }

            throw;
        }

        return new PaymentOperationResult(PaymentOperationStatus.RequestSubmitted, payment);
    }

    public async Task<PaymentOperationResult> CancelMembershipPurchaseAsync(
        string identityUserId,
        int transactionId,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await contextFactory.CreateDbContextAsync(cancellationToken);
        var payment = await dbContext.PaymentTransactions
            .Include(existing => existing.Member)
            .SingleOrDefaultAsync(
                existing => existing.Id == transactionId &&
                            existing.MembershipId != null &&
                            existing.Member.IdentityUserId == identityUserId,
                cancellationToken);
        if (payment is null)
        {
            return new PaymentOperationResult(PaymentOperationStatus.NotFound);
        }

        if (payment.Status != PaymentTransactionStatus.PendingReview)
        {
            return new PaymentOperationResult(PaymentOperationStatus.AlreadyProcessed, payment);
        }

        payment.Status = PaymentTransactionStatus.Cancelled;
        payment.ProcessedUtc = timeProvider.GetUtcNow().UtcDateTime;
        await dbContext.SaveChangesAsync(cancellationToken);
        return new PaymentOperationResult(PaymentOperationStatus.Cancelled, payment);
    }

    public async Task<PaymentOperationResult> ReviewMembershipPurchaseAsync(
        int transactionId,
        string employeeUserId,
        PaymentDecision decision,
        DateOnly startDate,
        CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(decision))
        {
            throw new ArgumentOutOfRangeException(nameof(decision));
        }

        await using var dbContext = await contextFactory.CreateDbContextAsync(cancellationToken);
        if (!await IsActiveFrontDeskEmployeeAsync(dbContext, employeeUserId, cancellationToken))
        {
            return new PaymentOperationResult(PaymentOperationStatus.NotAuthorized);
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        var payment = await dbContext.PaymentTransactions
            .Include(existing => existing.Member)
            .Include(existing => existing.Membership)
            .Include(existing => existing.Subscription)
                .ThenInclude(subscription => subscription!.Membership)
            .SingleOrDefaultAsync(existing => existing.Id == transactionId, cancellationToken);
        if (payment is null)
        {
            return new PaymentOperationResult(PaymentOperationStatus.NotFound);
        }

        if (payment.MembershipId is null || payment.Membership is null)
        {
            return new PaymentOperationResult(PaymentOperationStatus.ChargeUnavailable);
        }

        if (payment.Status != PaymentTransactionStatus.PendingReview)
        {
            return new PaymentOperationResult(
                PaymentOperationStatus.AlreadyProcessed,
                payment,
                payment.Subscription);
        }

        var processTime = timeProvider.GetUtcNow().UtcDateTime;
        if (decision == PaymentDecision.Approve)
        {
            var membership = await dbContext.Memberships
                .SingleOrDefaultAsync(
                    plan => plan.Id == payment.MembershipId && plan.IsActive,
                    cancellationToken);
            if (membership is null)
            {
                MarkProcessed(payment, employeeUserId, PaymentTransactionStatus.Denied, processTime);
                payment.OutcomeMessage = "The membership plan is no longer available.";
                await SaveChangesAsync(dbContext, transaction, cancellationToken);
                return new PaymentOperationResult(PaymentOperationStatus.PlanUnavailable, payment);
            }

            var currentSubscription = await dbContext.MembershipSubscriptions
                .Include(subscription => subscription.Membership)
                .Where(subscription =>
                    subscription.MemberId == payment.MemberId &&
                    subscription.Status == MembershipSubscriptionStatus.Active &&
                    subscription.StartDate <= startDate &&
                    subscription.EndDate >= startDate)
                .OrderByDescending(subscription => subscription.StartDate)
                .FirstOrDefaultAsync(cancellationToken);
            if (currentSubscription is not null)
            {
                MarkProcessed(payment, employeeUserId, PaymentTransactionStatus.Denied, processTime);
                payment.OutcomeMessage = "The member already has an active membership.";
                await SaveChangesAsync(dbContext, transaction, cancellationToken);
                return new PaymentOperationResult(
                    PaymentOperationStatus.AlreadyActive,
                    payment,
                    currentSubscription);
            }

            var existingSubscriptions = await dbContext.MembershipSubscriptions
                .Where(subscription => subscription.MemberId == payment.MemberId)
                .ToListAsync(cancellationToken);
            foreach (var subscription in existingSubscriptions.Where(subscription =>
                         subscription.Status == MembershipSubscriptionStatus.Active))
            {
                subscription.Status = MembershipSubscriptionStatus.Expired;
            }

            var newSubscription = new MembershipSubscription
            {
                MemberId = payment.MemberId,
                MembershipId = membership.Id,
                PaymentTransaction = payment,
                StartDate = startDate,
                EndDate = startDate.AddMonths(1).AddDays(-1),
                Status = MembershipSubscriptionStatus.Active
            };
            payment.Subscription = newSubscription;
            dbContext.MembershipSubscriptions.Add(newSubscription);
            payment.Member.MembershipId = membership.Id;
        }

        var resultingStatus = decision switch
        {
            PaymentDecision.Approve => PaymentTransactionStatus.Approved,
            PaymentDecision.Decline => PaymentTransactionStatus.Declined,
            PaymentDecision.Fail => PaymentTransactionStatus.Failed,
            PaymentDecision.Deny => PaymentTransactionStatus.Denied,
            _ => throw new ArgumentOutOfRangeException(nameof(decision))
        };
        MarkProcessed(payment, employeeUserId, resultingStatus, processTime);
        await SaveChangesAsync(dbContext, transaction, cancellationToken);
        return new PaymentOperationResult(
            MapStatus(resultingStatus),
            payment,
            payment.Subscription);
    }

    public async Task<PaymentOperationResult> ProcessAppointmentPaymentAsync(
        int appointmentId,
        string employeeUserId,
        PaymentDecision decision,
        string idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(decision))
        {
            throw new ArgumentOutOfRangeException(nameof(decision));
        }

        ValidateIdempotencyKey(idempotencyKey);
        await using var dbContext = await contextFactory.CreateDbContextAsync(cancellationToken);
        if (!await IsActiveFrontDeskEmployeeAsync(dbContext, employeeUserId, cancellationToken))
        {
            return new PaymentOperationResult(PaymentOperationStatus.NotAuthorized);
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        var existingAttempt = await dbContext.PaymentTransactions
            .Include(payment => payment.Appointment)
            .SingleOrDefaultAsync(
                payment => payment.IdempotencyKey == idempotencyKey,
                cancellationToken);
        if (existingAttempt is not null)
        {
            if (existingAttempt.AppointmentId != appointmentId ||
                existingAttempt.Status != GetStatus(decision))
            {
                return new PaymentOperationResult(PaymentOperationStatus.IdempotencyConflict);
            }

            return new PaymentOperationResult(
                PaymentOperationStatus.AlreadyProcessed,
                existingAttempt);
        }

        var appointment = await dbContext.Appointments
            .Include(existing => existing.Member)
            .Include(existing => existing.ServiceOffering)
            .SingleOrDefaultAsync(existing => existing.Id == appointmentId, cancellationToken);
        if (appointment is null)
        {
            return new PaymentOperationResult(PaymentOperationStatus.NotFound);
        }

        if (appointment.PaymentStatus.Equals("Paid", StringComparison.OrdinalIgnoreCase))
        {
            return new PaymentOperationResult(PaymentOperationStatus.AlreadyProcessed);
        }

        if (!IsOutstanding(appointment.PaymentStatus) || appointment.ServiceOffering.Price <= 0)
        {
            return new PaymentOperationResult(PaymentOperationStatus.ChargeUnavailable);
        }

        var status = GetStatus(decision);
        var payment = new PaymentTransaction
        {
            MemberId = appointment.MemberId,
            AppointmentId = appointment.Id,
            Amount = appointment.ServiceOffering.Price,
            Purpose = $"Service appointment: {appointment.ServiceOffering.Name}",
            Status = status,
            IdempotencyKey = idempotencyKey,
            CreatedUtc = timeProvider.GetUtcNow().UtcDateTime
        };
        MarkProcessed(payment, employeeUserId, status, payment.CreatedUtc);
        dbContext.PaymentTransactions.Add(payment);
        if (status == PaymentTransactionStatus.Approved)
        {
            appointment.PaymentStatus = "Paid";
        }

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync(cancellationToken);
            dbContext.ChangeTracker.Clear();
            var replayedAttempt = await dbContext.PaymentTransactions
                .SingleOrDefaultAsync(existing => existing.IdempotencyKey == idempotencyKey, cancellationToken);
            if (replayedAttempt is not null)
            {
                if (replayedAttempt.AppointmentId != appointmentId ||
                    replayedAttempt.Status != status)
                {
                    return new PaymentOperationResult(PaymentOperationStatus.IdempotencyConflict);
                }

                return new PaymentOperationResult(PaymentOperationStatus.AlreadyProcessed, replayedAttempt);
            }

            var completedPayment = await dbContext.PaymentTransactions
                .SingleOrDefaultAsync(
                    existing => existing.AppointmentId == appointmentId &&
                                existing.Status == PaymentTransactionStatus.Approved,
                    cancellationToken);
            if (completedPayment is not null)
            {
                return new PaymentOperationResult(
                    PaymentOperationStatus.AlreadyProcessed,
                    completedPayment);
            }

            throw;
        }

        return new PaymentOperationResult(MapStatus(status), payment);
    }

    private async Task<bool> IsActiveFrontDeskEmployeeAsync(
        ApplicationDbContext dbContext,
        string employeeUserId,
        CancellationToken cancellationToken)
    {
        var hasFrontDeskRole = await (
            from userRole in dbContext.UserRoles
            join role in dbContext.Roles on userRole.RoleId equals role.Id
            where userRole.UserId == employeeUserId && role.Name == StaffRoles.Desk
            select userRole.UserId)
            .AnyAsync(cancellationToken);
        return hasFrontDeskRole && await dbContext.Employees.AnyAsync(
            employee => employee.IdentityUserId == employeeUserId && employee.Status == "Active",
            cancellationToken);
    }

    private static async Task SaveChangesAsync(
        ApplicationDbContext dbContext,
        Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction transaction,
        CancellationToken cancellationToken)
    {
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private void MarkProcessed(
        PaymentTransaction payment,
        string employeeUserId,
        PaymentTransactionStatus status,
        DateTime processedUtc)
    {
        payment.Status = status;
        payment.ProcessedByIdentityUserId = employeeUserId;
        payment.ProcessedUtc = processedUtc;
        if (status is PaymentTransactionStatus.Approved or
            PaymentTransactionStatus.Declined or
            PaymentTransactionStatus.Failed)
        {
            payment.MockPaymentReference = $"MOCK-{Guid.NewGuid():N}";
        }

        if (status == PaymentTransactionStatus.Approved)
        {
            payment.ReceiptReference = $"RCP-{Guid.NewGuid():N}";
        }
    }

    private static bool IsOutstanding(string paymentStatus) =>
        paymentStatus.Equals("Unpaid", StringComparison.OrdinalIgnoreCase) ||
        paymentStatus.Equals("Outstanding", StringComparison.OrdinalIgnoreCase);

    private static PaymentTransactionStatus GetStatus(PaymentDecision decision) => decision switch
    {
        PaymentDecision.Approve => PaymentTransactionStatus.Approved,
        PaymentDecision.Decline => PaymentTransactionStatus.Declined,
        PaymentDecision.Fail => PaymentTransactionStatus.Failed,
        PaymentDecision.Deny => PaymentTransactionStatus.Denied,
        _ => throw new ArgumentOutOfRangeException(nameof(decision))
    };

    private static PaymentOperationStatus MapStatus(PaymentTransactionStatus status) => status switch
    {
        PaymentTransactionStatus.Approved => PaymentOperationStatus.Approved,
        PaymentTransactionStatus.Declined => PaymentOperationStatus.Declined,
        PaymentTransactionStatus.Failed => PaymentOperationStatus.Failed,
        PaymentTransactionStatus.Denied => PaymentOperationStatus.Denied,
        PaymentTransactionStatus.Cancelled => PaymentOperationStatus.Cancelled,
        PaymentTransactionStatus.PendingReview => PaymentOperationStatus.AlreadyPending,
        _ => throw new ArgumentOutOfRangeException(nameof(status))
    };

    private static PaymentOperationResult ToExistingOperation(PaymentTransaction payment)
    {
        if (payment.Status == PaymentTransactionStatus.PendingReview)
        {
            return new PaymentOperationResult(PaymentOperationStatus.AlreadyPending, payment);
        }

        return new PaymentOperationResult(
            MapStatus(payment.Status),
            payment,
            payment.Subscription);
    }

    private static void ValidateIdempotencyKey(string idempotencyKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(idempotencyKey);
        if (idempotencyKey.Length > 100)
        {
            throw new ArgumentOutOfRangeException(nameof(idempotencyKey));
        }
    }
}
