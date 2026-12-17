using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using WellnessCenterManagementSystem.Data;
using WellnessCenterManagementSystem.Models;
using WellnessCenterManagementSystem.Services;

namespace WellnessCenterManagementSystem.Pages;

[Microsoft.AspNetCore.Authorization.Authorize]
[ResponseCache(NoStore=true, Location=ResponseCacheLocation.None)]
public abstract class StaffPage(ApplicationDbContext context, UserManager<ApplicationUser> accounts) : PageModel
{
    protected ApplicationDbContext Db => context;
    protected UserManager<ApplicationUser> Users => accounts;
    [TempData] public string? Notice { get; set; }
    protected IActionResult Denied() => StatusCode(403);

    protected async Task<bool> Allowed(string role)
    {
        var actor = await Users.GetUserAsync(User);
        return actor != null && !await Users.IsLockedOutAsync(actor)
            && await Users.IsInRoleAsync(actor, role);
    }
}
