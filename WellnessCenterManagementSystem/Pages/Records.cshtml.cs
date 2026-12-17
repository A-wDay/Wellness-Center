using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.Data.Common;
using WellnessCenterManagementSystem.Data;
using WellnessCenterManagementSystem.Models;

namespace WellnessCenterManagementSystem.Pages;

[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class RecordsModel(ApplicationDbContext db, UserManager<ApplicationUser> users) : PageModel
{
    public const string SpecialistRole = "WellnessSpecialist";
    public List<Member> Clients { get; private set; } = [];
    public List<ClientRecord> History { get; private set; } = [];
    public Member? Selected { get; private set; }
    public bool Specialist { get; private set; }
    public string? ActorId { get; private set; }
    [TempData] public string? Confirmation { get; set; }
    [BindProperty] public Entry Input { get; set; } = new();

    public sealed class Entry
    {
        public int? Id { get; set; }
        public Guid? Version { get; set; }
        [StringLength(3000)] public string? Progress { get; set; }
        [StringLength(3000)] public string? Recommendation { get; set; }
    }

    // Reload current permissions and assignment on every read and inside each write transaction.
    private async Task<bool> LoadAsync(int? client)
    {
        var actor = await users.GetUserAsync(User);
        if (actor == null || await users.IsLockedOutAsync(actor)) return false;
        ActorId = actor.Id;
        Specialist = await users.IsInRoleAsync(actor, SpecialistRole);
        if (Specialist)
        {
            Clients = await db.ClientAssignments.AsNoTracking()
                .Where(a => a.SpecialistId == actor.Id && a.Member.IdentityUserId != actor.Id)
                .Select(a => a.Member).OrderBy(m => m.Name).ToListAsync();
            if (client == null) return true;
            Selected = Clients.SingleOrDefault(m => m.Id == client);
        }
        else
        {
            if (client != null || !await users.IsInRoleAsync(actor, "Member")) return false;
            Selected = await db.Members.AsNoTracking().SingleOrDefaultAsync(m => m.IdentityUserId == actor.Id);
        }
        if (Selected == null) return false;
        History = await db.ClientRecords.AsNoTracking().Where(r => r.MemberId == Selected.Id)
            .OrderByDescending(r => r.CreatedUtc).ThenByDescending(r => r.Id).ToListAsync();
        return true;
    }

    public async Task<IActionResult> OnGetAsync(int? client, int? edit)
    {
        if (!ModelState.IsValid || !await LoadAsync(client)) return StatusCode(403);
        if (edit != null)
        {
            var row = History.SingleOrDefault(r => r.Id == edit && r.SpecialistId == ActorId);
            if (!Specialist || row == null) return StatusCode(403);
            Input = new Entry { Id = row.Id, Version = row.Version, Progress = row.Progress,
                Recommendation = row.Recommendation };
        }
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(int client)
    {
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync();
            if (!await LoadAsync(client) || !Specialist || Selected == null) return StatusCode(403);
            if (string.IsNullOrWhiteSpace(Input.Progress) && string.IsNullOrWhiteSpace(Input.Recommendation))
                ModelState.AddModelError("", "Enter progress notes or a recommendation.");
            if (!ModelState.IsValid) return Page();

            var now = DateTime.UtcNow;
            ClientRecord record;
            if (Input.Id is int id)
            {
                var existing = await db.ClientRecords.SingleOrDefaultAsync(x =>
                    x.Id == id && x.MemberId == Selected.Id && x.SpecialistId == ActorId);
                if (existing == null) return StatusCode(403);
                if (existing.Version != Input.Version) return ConflictPage();
                record = existing;
            }
            else
            {
                record = new ClientRecord { MemberId = Selected.Id, SpecialistId = ActorId!, CreatedUtc = now };
                db.ClientRecords.Add(record);
            }
            record.Progress = Input.Progress?.Trim() ?? "";
            record.Recommendation = Input.Recommendation?.Trim() ?? "";
            record.UpdatedUtc = now;
            record.Version = Guid.NewGuid();
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
            Confirmation = "Record saved. The member can now see this entry.";
            return RedirectToPage("/Records", new { client });
        }
        catch (DbUpdateConcurrencyException) { return ConflictPage(); }
        catch (Exception ex) when (ex is DbUpdateException or DbException)
        {
            return StatusCode(503, "Could not save the record. Please try again.");
        }
    }

    private IActionResult ConflictPage()
    {
        ModelState.AddModelError("", "This entry changed. Reopen it from the history before saving.");
        return Page();
    }
}
