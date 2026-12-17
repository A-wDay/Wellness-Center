using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WellnessCenterManagementSystem.Data;
using WellnessCenterManagementSystem.Models;
using WellnessCenterManagementSystem.Services;

namespace WellnessCenterManagementSystem.Pages;

public sealed class AssignmentsModel(ApplicationDbContext db, UserManager<ApplicationUser> users) : StaffPage(db, users)
{
    public List<ApplicationUser> Specialists { get; private set; } = [];
    public List<Member> Clients { get; private set; } = [];
    public List<ClientAssignment> Links { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await Allowed(StaffRoles.Admin)) return Denied();
        Specialists = (await Users.GetUsersInRoleAsync(StaffRoles.Specialist))
            .Concat(await Users.GetUsersInRoleAsync(StaffRoles.FitnessInstructor))
            .DistinctBy(x => x.Id).OrderBy(x=>x.FullName).ToList();
        Clients = await Db.Members.Where(m=>m.IdentityUserId != null &&
            !Db.Employees.Any(e=>e.IdentityUserId == m.IdentityUserId)).OrderBy(m=>m.Name).ToListAsync();
        Links = await Db.ClientAssignments.Include(x=>x.Member).ToListAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(string specialist, int client, string operation)
    {
        await using var tx = await Db.Database.BeginTransactionAsync();
        if (!await Allowed(StaffRoles.Admin)) return Denied();
        if (!ModelState.IsValid || operation is not ("assign" or "remove")) return BadRequest();
        var link = await Db.ClientAssignments.FindAsync(specialist,client);
        if (operation == "remove")
        {
            if (link == null) return NotFound();
            Db.ClientAssignments.Remove(link);
        }
        else
        {
            var user = await Users.FindByIdAsync(specialist);
            if (user == null ||
                (!await Users.IsInRoleAsync(user, StaffRoles.Specialist) &&
                 !await Users.IsInRoleAsync(user, StaffRoles.FitnessInstructor)) ||
                !await Db.Members.AnyAsync(m=>m.Id == client && m.IdentityUserId != null &&
                    m.IdentityUserId != specialist && !Db.Employees.Any(e=>e.IdentityUserId == m.IdentityUserId)))
                return Denied();
            if (link != null) { Notice="Already assigned."; return RedirectToPage(); }
            Db.ClientAssignments.Add(new ClientAssignment { SpecialistId=specialist, MemberId=client });
        }
        await Db.SaveChangesAsync();
        await tx.CommitAsync();
        Notice = operation == "assign" ? "Client assigned." : "Access removed. Records retained.";
        return RedirectToPage();
    }
}
