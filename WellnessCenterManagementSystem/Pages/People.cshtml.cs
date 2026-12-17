using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using WellnessCenterManagementSystem.Data;
using WellnessCenterManagementSystem.Models;
using WellnessCenterManagementSystem.Services;

namespace WellnessCenterManagementSystem.Pages;

// US-13 and US-15 share the Identity login and validation workflow.
public sealed class PeopleModel(ApplicationDbContext db, UserManager<ApplicationUser> users) : StaffPage(db, users)
{
    public bool Staff => RouteData.Values["kind"]?.ToString() == "employees";
    public string PathName => Staff ? "/staff/employees" : "/staff/customers";
    private string Permission => Staff ? StaffRoles.Admin : StaffRoles.Desk;
    public record Person(int Id, string Name, string Email, string? Role);
    public List<Person> Rows { get; private set; } = [];
    [BindProperty] public PersonInput Input { get; set; } = new();
    public class PersonInput
    {
        public int? Id { get; set; }
        [Required, StringLength(100,MinimumLength=2)] public string Name { get; set; } = "";
        [Required, EmailAddress, StringLength(254)] public string Email { get; set; } = "";
        [Phone, StringLength(30)] public string? Phone { get; set; }
        [StringLength(500)] public string? Qualifications { get; set; }
        public List<string> Roles { get; set; } = [];
        [StringLength(128)] public string? Password { get; set; }
    }

    private IQueryable<Member> Customers => Db.Members.Where(m => m.IdentityUserId != null &&
        !Db.Employees.Any(e => e.IdentityUserId == m.IdentityUserId) &&
        !Db.UserRoles.Any(r => r.UserId == m.IdentityUserId &&
            Db.Roles.Any(role => role.Id == r.RoleId && role.Name != "Member")));

    private async Task ListAsync(string? q = null)
    {
        string term = q?.Trim().ToUpperInvariant() ?? "";
        if (Staff)
        {
            var employees = await Db.Employees.Where(e => e.Name.ToUpper().Contains(term) || e.Email.ToUpper().Contains(term))
                .OrderBy(e => e.Name).ToListAsync();
            var links = await (from link in Db.UserRoles join role in Db.Roles on link.RoleId equals role.Id
                               where StaffRoles.All.Contains(role.Name!)
                               select new { link.UserId, role.Name }).ToListAsync();
            var byUser = links.ToLookup(x => x.UserId, x => x.Name);
            Rows = employees.Select(e => new Person(e.Id, e.Name, e.Email, e.IdentityUserId == null
                ? e.Role : string.Join(", ", byUser[e.IdentityUserId].OrderBy(x => x)))).ToList();
            return;
        }
        Rows = await Customers.Where(m => m.Name.ToUpper().Contains(term) || m.Email.ToUpper().Contains(term))
                .OrderBy(m => m.Name).Select(m => new Person(m.Id,m.Name,m.Email,null)).ToListAsync();
    }

    public async Task<IActionResult> OnGetAsync(int? edit, string? q)
    {
        if (!await Allowed(Permission)) return Denied();
        await ListAsync(q);
        if (edit != null)
        {
            var e = Staff ? await Db.Employees.FindAsync(edit.Value) : null;
            var m = Staff ? null : await Customers.SingleOrDefaultAsync(x => x.Id == edit);
            var key = e?.IdentityUserId ?? m?.IdentityUserId;
            if (key == null) return Denied();
            var user = await Users.FindByIdAsync(key);
            if (user == null) return Denied();
            Input = new() { Id=edit, Name=user.FullName, Email=user.Email!, Phone=user.PhoneNumber,
                Roles=Staff ? StaffRoles.All.Intersect(await Users.GetRolesAsync(user)).ToList() : [], Qualifications=e?.Qualifications };
        }
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        await using var tx = await Db.Database.BeginTransactionAsync();
        if (!await Allowed(Permission)) return Denied();
        await ListAsync();
        if (!Staff && Input.Roles.Count > 0) return Denied();
        var selected = StaffRoles.All.Intersect(Input.Roles).ToList();
        if (Staff && (selected.Count == 0 || selected.Count != Input.Roles.Count))
            ModelState.AddModelError("", "Choose at least one valid staff role. Select each role only once.");
        if (Input.Id == null && string.IsNullOrWhiteSpace(Input.Password))
            ModelState.AddModelError("", "Enter an initial password.");
        if (!ModelState.IsValid) return Page();

        var employee = Staff && Input.Id.HasValue ? await Db.Employees.FindAsync(Input.Id.Value) : null;
        var member = !Staff && Input.Id.HasValue ? await Customers.SingleOrDefaultAsync(m => m.Id == Input.Id) : null;
        var key = employee?.IdentityUserId ?? member?.IdentityUserId;
        if (Input.Id != null && key == null) return Denied();
        var user = key == null ? new ApplicationUser() : await Users.FindByIdAsync(key);
        if (user == null) return Denied();
        if (Staff && key == Users.GetUserId(User) && !selected.Contains(StaffRoles.Admin))
            return Invalid("You cannot remove your own administrator access.");
        var email = Input.Email.Trim();
        var existing = await Users.FindByEmailAsync(email);
        if ((existing != null && existing.Id != key) ||
            await Db.Members.AnyAsync(m => m.Email.ToUpper() == email.ToUpper() && (m.IdentityUserId == null || m.IdentityUserId != key)) ||
            await Db.Employees.AnyAsync(e => e.Email.ToUpper() == email.ToUpper() && (e.IdentityUserId == null || e.IdentityUserId != key)))
            return Invalid("An account already uses that email.");
        user.FullName = Input.Name.Trim();
        if (user.FullName.Length < 2) return Invalid("Enter a full name.");
        user.UserName = user.Email = email;
        user.PhoneNumber = Input.Phone?.Trim();
        try
        {
            var saved = key == null ? await Users.CreateAsync(user, Input.Password!) : await Users.UpdateAsync(user);
            if (!saved.Succeeded) return Invalid(string.Join(" ", saved.Errors.Select(x => x.Description)));
            if (Staff)
            {
                var roles = await Users.GetRolesAsync(user);
                var removed = roles.Intersect(StaffRoles.All).Except(selected).ToArray();
                var added = selected.Except(roles).ToArray();
                if (removed.Length > 0 && !(await Users.RemoveFromRolesAsync(user, removed)).Succeeded)
                    return Invalid("Role change failed.");
                if (added.Length > 0 && !(await Users.AddToRolesAsync(user, added)).Succeeded)
                    return Invalid("Role change failed.");
                if (removed.Contains(StaffRoles.Specialist))
                    Db.ClientAssignments.RemoveRange(Db.ClientAssignments.Where(a => a.SpecialistId == user.Id));
                if (employee == null)
                {
                    employee = new Employee { IdentityUserId=user.Id, Status="Active" };
                    Db.Employees.Add(employee);
                }
                // Keep a primary label for older screens. Identity holds all permissions.
                if (!selected.Contains(employee.Role)) employee.Role = selected[0];
                employee.Qualifications = Input.Qualifications?.Trim() ?? "";
                employee.Name = user.FullName;
                employee.Email = email;
                member = await Db.Members.SingleOrDefaultAsync(m => m.IdentityUserId == user.Id);
            }
            else if (member == null)
            {
                if (!(await Users.AddToRoleAsync(user,"Member")).Succeeded) return Invalid("Member role unavailable.");
                member = new Member { IdentityUserId=user.Id };
                Db.Members.Add(member);
            }
            if (member != null) { member.Name=user.FullName; member.Email=email; }
            await Db.SaveChangesAsync();
            await tx.CommitAsync();
        }
        catch (DbUpdateException) { return Invalid("Account could not be saved. Check for a duplicate email."); }
        Notice = Input.Id == null ? "Account created." : "Account updated. Reload Account to see updated navigation.";
        return LocalRedirect(PathName);
    }

    private IActionResult Invalid(string message)
    {
        ModelState.AddModelError("",message);
        return Page();
    }
}
