using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using WellnessCenterManagementSystem.Data;
using WellnessCenterManagementSystem.Models;

namespace WellnessCenterManagementSystem.Services;

public enum MemberProfileUpdateResult
{
    Updated,
    UserNotFound,
    MemberProfileNotFound,
    NotMember,
    EmailAlreadyInUse,
    UpdateFailed
}

public sealed class MemberProfileService(
    UserManager<ApplicationUser> userManager,
    ApplicationDbContext dbContext,
    ILogger<MemberProfileService> logger)
{
    public async Task<MemberProfileUpdateResult> UpdateAsync(
        string identityUserId,
        string name,
        string email,
        string? phoneNumber,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        var user = await userManager.FindByIdAsync(identityUserId);
        if (user is null)
        {
            return await RollbackAsync(transaction, MemberProfileUpdateResult.UserNotFound, cancellationToken);
        }

        if (!await userManager.IsInRoleAsync(user, "Member"))
        {
            return await RollbackAsync(transaction, MemberProfileUpdateResult.NotMember, cancellationToken);
        }

        var member = await dbContext.Members
            .SingleOrDefaultAsync(profile => profile.IdentityUserId == identityUserId, cancellationToken);
        if (member is null)
        {
            return await RollbackAsync(transaction, MemberProfileUpdateResult.MemberProfileNotFound, cancellationToken);
        }

        var emailResult = await userManager.SetEmailAsync(user, email);
        if (!emailResult.Succeeded)
        {
            return await RollbackIdentityUpdateAsync(transaction, emailResult, cancellationToken);
        }

        var usernameResult = await userManager.SetUserNameAsync(user, email);
        if (!usernameResult.Succeeded)
        {
            return await RollbackIdentityUpdateAsync(transaction, usernameResult, cancellationToken);
        }

        user.FullName = name;
        user.PhoneNumber = phoneNumber;
        var updateResult = await userManager.UpdateAsync(user);
        if (!updateResult.Succeeded)
        {
            return await RollbackIdentityUpdateAsync(transaction, updateResult, cancellationToken);
        }

        member.Name = name;
        member.Email = email;
        member.PhoneNumber = phoneNumber;
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return MemberProfileUpdateResult.Updated;
    }

    private async Task<MemberProfileUpdateResult> RollbackIdentityUpdateAsync(
        Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction transaction,
        IdentityResult result,
        CancellationToken cancellationToken)
    {
        if (result.Errors.Any(error => error.Code is "DuplicateEmail" or "DuplicateUserName"))
        {
            await transaction.RollbackAsync(cancellationToken);
            return MemberProfileUpdateResult.EmailAlreadyInUse;
        }

        logger.LogWarning(
            "Member profile update was rejected by Identity validation: {ErrorCodes}",
            string.Join(", ", result.Errors.Select(error => error.Code)));
        await transaction.RollbackAsync(cancellationToken);
        return MemberProfileUpdateResult.UpdateFailed;
    }

    private static async Task<MemberProfileUpdateResult> RollbackAsync(
        Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction transaction,
        MemberProfileUpdateResult result,
        CancellationToken cancellationToken)
    {
        await transaction.RollbackAsync(cancellationToken);
        return result;
    }
}
