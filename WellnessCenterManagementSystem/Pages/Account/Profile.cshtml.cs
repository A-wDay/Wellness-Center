using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using WellnessCenterManagementSystem.Models;
using WellnessCenterManagementSystem.Services;

namespace WellnessCenterManagementSystem.Pages.Account;

[Authorize(Roles = "Member")]
public sealed class ProfileModel(
    UserManager<ApplicationUser> userManager,
    MemberProfileService profileService,
    ILogger<ProfileModel> logger) : PageModel
{
    [BindProperty]
    public InputModel Input { get; set; } = new();

    public IActionResult OnGet() => LocalRedirect("/account");

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var user = await userManager.GetUserAsync(User);
        if (user is null)
        {
            return Forbid();
        }

        try
        {
            var result = await profileService.UpdateAsync(
                user.Id,
                Input.Name.Trim(),
                Input.Email.Trim(),
                string.IsNullOrWhiteSpace(Input.PhoneNumber) ? null : Input.PhoneNumber.Trim(),
                cancellationToken);

            switch (result)
            {
                case MemberProfileUpdateResult.Updated:
                    return LocalRedirect("/account?profileUpdated=true");
                case MemberProfileUpdateResult.EmailAlreadyInUse:
                    ModelState.AddModelError(nameof(Input.Email), "That email address is already associated with another account.");
                    return Page();
                case MemberProfileUpdateResult.MemberProfileNotFound:
                case MemberProfileUpdateResult.NotMember:
                    return Forbid();
                case MemberProfileUpdateResult.UserNotFound:
                    return Forbid();
                default:
                    ModelState.AddModelError(string.Empty, "Your profile could not be updated. Please try again.");
                    return Page();
            }
        }
        catch (Exception exception) when (exception is DbUpdateException or InvalidOperationException)
        {
            logger.LogError(exception, "Could not update the signed-in member profile.");
            ModelState.AddModelError(string.Empty, "Your profile could not be updated. Please try again.");
            return Page();
        }
    }

    public sealed class InputModel
    {
        [Required]
        [StringLength(100, MinimumLength = 2)]
        public string Name { get; set; } = string.Empty;

        [Required]
        [EmailAddress]
        [StringLength(254)]
        public string Email { get; set; } = string.Empty;

        [Phone]
        [StringLength(32)]
        public string? PhoneNumber { get; set; }
    }
}
