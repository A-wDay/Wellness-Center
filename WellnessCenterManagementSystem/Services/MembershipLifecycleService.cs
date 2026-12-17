using Microsoft.EntityFrameworkCore;
using WellnessCenterManagementSystem.Data;
using WellnessCenterManagementSystem.Models;

namespace WellnessCenterManagementSystem.Services;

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

}
