using Microsoft.EntityFrameworkCore;
using WellnessCenterManagementSystem.Data;
using WellnessCenterManagementSystem.Models;

namespace WellnessCenterManagementSystem.Services;

public enum ClassRegistrationResult
{
    Registered,
    AccountNotLinked,
    ActivityUnavailable,
    MembershipRequired,
    AlreadyRegistered,
    Full
}

public enum ClassRegistrationCancellationResult
{
    Cancelled,
    NotFoundOrNotOwned,
    AlreadyStarted
}

public sealed record UpcomingActivity(
    ClassOrEvent Activity,
    int RegistrationCount,
    int Capacity,
    int? RegistrationId,
    bool HasRequiredMembership)
{
    public int RemainingCapacity => Math.Max(0, Capacity - RegistrationCount);
}

public sealed class ClassRegistrationService(
    IDbContextFactory<ApplicationDbContext> contextFactory,
    TimeProvider timeProvider)
{
    private const string RegisteredStatus = "Registered";
    private const string CancelledStatus = "Cancelled";

    public async Task<IReadOnlyList<UpcomingActivity>> GetUpcomingAsync(
        string? identityUserId,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await contextFactory.CreateDbContextAsync(cancellationToken);
        var now = DateTime.SpecifyKind(timeProvider.GetLocalNow().DateTime, DateTimeKind.Unspecified);
        var activities = await dbContext.ClassOrEvents
            .AsNoTracking()
            .Include(activity => activity.Employee)
            .Include(activity => activity.Facility)
            .Where(activity =>
                activity.StartsAt > now &&
                activity.Status.ToLower() != CancelledStatus.ToLower())
            .OrderBy(activity => activity.StartsAt)
            .ToListAsync(cancellationToken);

        if (activities.Count == 0)
        {
            return [];
        }

        var activityIds = activities.Select(activity => activity.Id).ToArray();
        var counts = await dbContext.ClassRegistrations
            .Where(registration =>
                activityIds.Contains(registration.ClassOrEventId) &&
                registration.Status == RegisteredStatus)
            .GroupBy(registration => registration.ClassOrEventId)
            .Select(group => new { ActivityId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(item => item.ActivityId, item => item.Count, cancellationToken);

        int? memberId = null;
        if (!string.IsNullOrEmpty(identityUserId))
        {
            memberId = await dbContext.Members
                .Where(member => member.IdentityUserId == identityUserId)
                .Select(member => (int?)member.Id)
                .SingleOrDefaultAsync(cancellationToken);
        }

        var registrations = memberId is null
            ? new Dictionary<int, int>()
            : await dbContext.ClassRegistrations
                .Where(registration =>
                    registration.MemberId == memberId.Value &&
                    registration.Status == RegisteredStatus &&
                    activityIds.Contains(registration.ClassOrEventId))
                .ToDictionaryAsync(
                    registration => registration.ClassOrEventId,
                    registration => registration.Id,
                    cancellationToken);

        var subscriptions = memberId is null
            ? []
            : await dbContext.MembershipSubscriptions
                .AsNoTracking()
                .Where(subscription =>
                    subscription.MemberId == memberId.Value &&
                    subscription.Status == MembershipSubscriptionStatus.Active)
                .ToListAsync(cancellationToken);

        return activities.Select(activity =>
        {
            var capacity = Math.Min(activity.Capacity, activity.Facility.Capacity);
            var activityDate = DateOnly.FromDateTime(activity.StartsAt);
            var hasRequiredMembership = subscriptions.Any(subscription =>
                subscription.IsActiveOn(activityDate));
            return new UpcomingActivity(
                activity,
                counts.GetValueOrDefault(activity.Id),
                capacity,
                registrations.TryGetValue(activity.Id, out var registrationId) ? registrationId : null,
                hasRequiredMembership);
        }).ToList();
    }

    public async Task<ClassRegistrationResult> RegisterAsync(
        string identityUserId,
        int activityId,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        var member = await dbContext.Members
            .SingleOrDefaultAsync(
                profile => profile.IdentityUserId == identityUserId,
                cancellationToken);
        if (member is null)
        {
            return ClassRegistrationResult.AccountNotLinked;
        }

        var activity = await dbContext.ClassOrEvents
            .Include(item => item.Facility)
            .SingleOrDefaultAsync(item => item.Id == activityId, cancellationToken);
        var now = DateTime.SpecifyKind(timeProvider.GetLocalNow().DateTime, DateTimeKind.Unspecified);
        if (activity is null ||
            activity.StartsAt <= now ||
            activity.EndsAt <= activity.StartsAt ||
            activity.Status.Equals(CancelledStatus, StringComparison.OrdinalIgnoreCase) ||
            activity.Capacity <= 0 ||
            activity.Facility.Capacity <= 0)
        {
            return ClassRegistrationResult.ActivityUnavailable;
        }

        var alreadyRegistered = await dbContext.ClassRegistrations.AnyAsync(
            registration =>
                registration.MemberId == member.Id &&
                registration.ClassOrEventId == activity.Id &&
                registration.Status == RegisteredStatus,
            cancellationToken);
        if (alreadyRegistered)
        {
            return ClassRegistrationResult.AlreadyRegistered;
        }

        if (activity.RequiresMembership)
        {
            var activityDate = DateOnly.FromDateTime(activity.StartsAt);
            var hasActiveMembership = await dbContext.MembershipSubscriptions.AnyAsync(
                subscription =>
                    subscription.MemberId == member.Id &&
                    subscription.Status == MembershipSubscriptionStatus.Active &&
                    subscription.StartDate <= activityDate &&
                    subscription.EndDate >= activityDate,
                cancellationToken);
            if (!hasActiveMembership)
            {
                return ClassRegistrationResult.MembershipRequired;
            }
        }

        var capacity = Math.Min(activity.Capacity, activity.Facility.Capacity);
        var registrationCount = await dbContext.ClassRegistrations.CountAsync(
            registration =>
                registration.ClassOrEventId == activity.Id &&
                registration.Status == RegisteredStatus,
            cancellationToken);
        if (registrationCount >= capacity)
        {
            return ClassRegistrationResult.Full;
        }

        dbContext.ClassRegistrations.Add(new ClassRegistration
        {
            MemberId = member.Id,
            ClassOrEventId = activity.Id,
            RegisteredAt = now,
            Status = RegisteredStatus
        });
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ClassRegistrationResult.Registered;
    }

    public async Task<ClassRegistrationCancellationResult> CancelAsync(
        string identityUserId,
        int registrationId,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        var registration = await dbContext.ClassRegistrations
            .Include(item => item.ClassOrEvent)
            .SingleOrDefaultAsync(
                item =>
                    item.Id == registrationId &&
                    item.Member.IdentityUserId == identityUserId &&
                    item.Status == RegisteredStatus,
                cancellationToken);
        if (registration is null)
        {
            return ClassRegistrationCancellationResult.NotFoundOrNotOwned;
        }

        var now = DateTime.SpecifyKind(timeProvider.GetLocalNow().DateTime, DateTimeKind.Unspecified);
        if (registration.ClassOrEvent.StartsAt <= now)
        {
            return ClassRegistrationCancellationResult.AlreadyStarted;
        }

        registration.Status = CancelledStatus;
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ClassRegistrationCancellationResult.Cancelled;
    }
}
