using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using WellnessCenterManagementSystem.Data;
using WellnessCenterManagementSystem.Models;
using WellnessCenterManagementSystem.Services;

namespace WellnessCenterManagementSystem.Pages;

public sealed class OfferingsModel(ApplicationDbContext db, UserManager<ApplicationUser> users) : StaffPage(db, users)
{
    public List<ServiceOffering> Rows { get; private set; } = [];
    [BindProperty] public Details Input { get; set; } = new();
    public class Details
    {
        public int? Id { get; set; }
        [Required,StringLength(100)] public string Name { get; set; } = "";
        [Required,StringLength(500)] public string Description { get; set; } = "";
        [Required,Range(typeof(decimal),"0","99999999.99")] public decimal? Price { get; set; }
        [Required,StringLength(20)] public string Unit { get; set; } = "session";
        [Required,Range(1,1440)] public int? Minutes { get; set; }
        [Required,StringLength(500)] public string Hours { get; set; } = "";
        public bool Included { get; set; }
        public bool MembersOnly { get; set; }
    }

    public async Task<IActionResult> OnGetAsync(int? edit)
    {
        if (!await Allowed(StaffRoles.Admin)) return Denied();
        Rows = await Db.ServiceOfferings.AsNoTracking().OrderBy(s => s.Name).ToListAsync();
        if (edit.HasValue)
        {
            var s = Rows.Find(x => x.Id == edit);
            if (s == null) return NotFound();
            Input = new Details { Id=s.Id, Name=s.Name, Description=s.Description, Price=s.Price,
                Unit=s.PriceUnit, Minutes=s.DurationMinutes, Hours=s.OperatingHours ?? "",
                Included=s.IncludedWithMembership, MembersOnly=s.RequiresMembership };
        }
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        await using var tx = await Db.Database.BeginTransactionAsync();
        if (!await Allowed(StaffRoles.Admin)) return Denied();
        Rows = await Db.ServiceOfferings.AsNoTracking().OrderBy(s=>s.Name).ToListAsync();
        if (Input.Price is decimal price && decimal.Round(price,2) != price)
            ModelState.AddModelError("", "Use at most two decimal places.");
        if (Rows.Any(x=>x.Id != Input.Id && string.Equals(x.Name,Input.Name?.Trim(),StringComparison.OrdinalIgnoreCase)))
            ModelState.AddModelError("", "That service already exists. Edit or restore it.");
        if (!ModelState.IsValid) return Page();
        var s = Input.Id.HasValue ? await Db.ServiceOfferings.FindAsync(Input.Id.Value) : new ServiceOffering();
        if (s == null) return NotFound();
        if (Input.Id == null) Db.ServiceOfferings.Add(s);
        s.Name=Input.Name!.Trim();
        s.Description=Input.Description.Trim();
        s.Price=Input.Price!.Value;
        s.PriceUnit=Input.Unit.Trim();
        s.DurationMinutes=Input.Minutes;
        s.OperatingHours=Input.Hours.Trim();
        s.IncludedWithMembership=Input.Included;
        s.RequiresMembership=Input.MembersOnly;
        await Db.SaveChangesAsync();
        await tx.CommitAsync();
        Notice="Service saved.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostVisibilityAsync(int id, string actionName)
    {
        await using var tx = await Db.Database.BeginTransactionAsync();
        if (!await Allowed(StaffRoles.Admin)) return Denied();
        if (actionName is not ("remove" or "restore")) return BadRequest();
        var s = await Db.ServiceOfferings.FindAsync(id);
        if (s == null) return NotFound();
        if (actionName == "remove" && await Db.Appointments.AnyAsync(a => a.ServiceOfferingId == id &&
            a.Status.ToUpper() != "CANCELLED" && a.Status.ToUpper() != "CANCELED" && a.Status.ToUpper() != "COMPLETED"))
        {
            Notice="Resolve open appointments before removing this service.";
            return RedirectToPage();
        }
        s.IsActive=actionName=="restore";
        await Db.SaveChangesAsync();
        await tx.CommitAsync();
        Notice=s.IsActive ? "Service restored." : "Removed from the catalog. History retained.";
        return RedirectToPage();
    }
}
