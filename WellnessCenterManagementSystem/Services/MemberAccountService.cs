using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using WellnessCenterManagementSystem.Data;
using WellnessCenterManagementSystem.Models;

namespace WellnessCenterManagementSystem.Services;

public sealed class MemberAccountService(
    UserManager<ApplicationUser> userManager,
    ApplicationDbContext dbContext)
{
    public async Task<MemberAccountUpdateResult> UpdateAsync(
        string userId,
        string name,
        string email,
        string? currentPassword,
        string? newPassword,
        CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByIdAsync(userId);
        var member = await dbContext.Members
            .SingleOrDefaultAsync(profile => profile.IdentityUserId == userId, cancellationToken);
        if (user is null || member is null)
        {
            return MemberAccountUpdateResult.Failed("The member account could not be found.");
        }

        name = name.Trim();
        email = email.Trim();
        var emailChanged = !string.Equals(user.Email, email, StringComparison.Ordinal);
        var passwordChanged = !string.IsNullOrEmpty(newPassword);
        if ((emailChanged || passwordChanged) && string.IsNullOrEmpty(currentPassword))
        {
            return MemberAccountUpdateResult.Failed("Enter your current password to change your email or password.");
        }

        if ((emailChanged || passwordChanged) &&
            !await userManager.CheckPasswordAsync(user, currentPassword!))
        {
            return MemberAccountUpdateResult.Failed("Your current password is incorrect.");
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        user.FullName = name;
        if (emailChanged)
        {
            user.Email = email;
            user.UserName = email;
        }

        member.Name = name;
        member.Email = email;

        var updateResult = await userManager.UpdateAsync(user);
        if (!updateResult.Succeeded)
        {
            await transaction.RollbackAsync(cancellationToken);
            return MemberAccountUpdateResult.Failed(updateResult.Errors.First().Description);
        }

        if (passwordChanged)
        {
            var passwordResult = await userManager.ChangePasswordAsync(user, currentPassword!, newPassword!);
            if (!passwordResult.Succeeded)
            {
                await transaction.RollbackAsync(cancellationToken);
                return MemberAccountUpdateResult.Failed(passwordResult.Errors.First().Description);
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return MemberAccountUpdateResult.Success(emailChanged);
    }
}

public sealed record MemberAccountUpdateResult(bool Succeeded, bool EmailChanged, string? Error)
{
    public static MemberAccountUpdateResult Success(bool emailChanged) => new(true, emailChanged, null);

    public static MemberAccountUpdateResult Failed(string error) => new(false, false, error);
}
