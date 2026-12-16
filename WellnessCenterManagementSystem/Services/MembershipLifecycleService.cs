using Microsoft.EntityFrameworkCore;
using WellnessCenterManagementSystem.Data;
using WellnessCenterManagementSystem.Models;

namespace WellnessCenterManagementSystem.Services;

public enum MembershipActivationResult
{
    Activated,
    AlreadyActive,
    AccountNotLinked,
    PlanUnavailable
}

public sealed class MembershipLifecycleService(IDbContextFactory<ApplicationDbContext> contextFactory)
{
    public async Task<IReadOnlyList<Membership>> GetActivePlansAsync(
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await dbContext.Memberships
            .AsNoTracking()
            .Where(membership => membership.IsActive)
            .OrderBy(membership => membership.Price)
            .ToListAsync(cancellationToken);
    }

    public async Task<MembershipSubscription?> GetCurrentSubscriptionAsync(
        string identityUserId,
        DateOnly today,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await dbContext.MembershipSubscriptions
            .AsNoTracking()
            .Include(subscription => subscription.Membership)
            .Where(subscription =>
                subscription.Member.IdentityUserId == identityUserId &&
                subscription.Status == MembershipSubscriptionStatus.Active &&
                subscription.StartDate <= today &&
                subscription.EndDate >= today)
            .OrderByDescending(subscription => subscription.StartDate)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<MembershipActivationResult> ActivateAsync(
        string identityUserId,
        int membershipId,
        DateOnly startDate,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await contextFactory.CreateDbContextAsync(cancellationToken);
        var member = await dbContext.Members
            .SingleOrDefaultAsync(
                profile => profile.IdentityUserId == identityUserId,
                cancellationToken);

        if (member is null)
        {
            return MembershipActivationResult.AccountNotLinked;
        }

        var membership = await dbContext.Memberships
            .SingleOrDefaultAsync(
                plan => plan.Id == membershipId && plan.IsActive,
                cancellationToken);

        if (membership is null)
        {
            return MembershipActivationResult.PlanUnavailable;
        }

        var existingSubscriptions = await dbContext.MembershipSubscriptions
            .Where(subscription => subscription.MemberId == member.Id)
            .ToListAsync(cancellationToken);

        if (existingSubscriptions.Any(subscription =>
                subscription.Status == MembershipSubscriptionStatus.Active &&
                subscription.EndDate >= startDate))
        {
            return MembershipActivationResult.AlreadyActive;
        }

        foreach (var subscription in existingSubscriptions.Where(subscription =>
                     subscription.Status == MembershipSubscriptionStatus.Active))
        {
            subscription.Status = MembershipSubscriptionStatus.Expired;
        }

        dbContext.MembershipSubscriptions.Add(new MembershipSubscription
        {
            MemberId = member.Id,
            MembershipId = membership.Id,
            StartDate = startDate,
            EndDate = startDate.AddMonths(1).AddDays(-1),
            Status = MembershipSubscriptionStatus.Active
        });
        member.MembershipId = membership.Id;

        await dbContext.SaveChangesAsync(cancellationToken);
        return MembershipActivationResult.Activated;
    }
}
