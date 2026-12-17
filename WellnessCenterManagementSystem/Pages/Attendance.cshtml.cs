using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using WellnessCenterManagementSystem.Data;
using WellnessCenterManagementSystem.Models;
using WellnessCenterManagementSystem.Services;

namespace WellnessCenterManagementSystem.Pages;

public sealed class AttendanceModel(
    ApplicationDbContext db,
    UserManager<ApplicationUser> users,
    ChildAttendanceService attendanceService) : StaffPage(db, users)
{
    public const string CoordinatorRole = StaffRoles.ChildcareCoordinator;
    public List<ChildRegistration> Children { get; private set; } = [];
    public ChildRegistration? SelectedChild { get; private set; }
    public RegistrationInput Registration { get; set; } = new();
    public List<Member> Guardians { get; private set; } = [];
    public bool Linked(ChildRegistration child) => Guardians.Any(g => g.Id == child.GuardianMemberId);
    private const string Duplicate = "This child is already registered with that guardian. Open the existing registration.";
    [BindProperty] public int ChildId { get; set; }
    [BindProperty] public int PickupPersonId { get; set; }

    public sealed class RegistrationInput
    {
        [Required, StringLength(100, MinimumLength = 2)]
        public string FullName { get; set; } = "";

        [Required]
        public DateOnly? DateOfBirth { get; set; }

        [Required]
        public int? GuardianMemberId { get; set; }
        public bool AdultVerified { get; set; }

        [Required, Phone, StringLength(30)]
        public string GuardianPhone { get; set; } = "";

        [Required, StringLength(1000)]
        public string AuthorizedPickupNames { get; set; } = "";
    }

    public async Task<IActionResult> OnGetAsync(int? childId = null)
    {
        if (!await Allowed(CoordinatorRole)) return Denied();
        await LoadChildrenAsync(childId);
        return Page();
    }

    public async Task<IActionResult> OnPostRegisterAsync(RegistrationInput registration)
    {
        if (!await Allowed(CoordinatorRole)) return Denied();

        Registration = registration;
        var guardian = await attendanceService.Guardians().SingleOrDefaultAsync(m => m.Id == registration.GuardianMemberId);
        if (guardian == null || !registration.AdultVerified)
            ModelState.AddModelError("", "Select a registered member and confirm the adult guardian's identity.");
        var pickupNames = (Registration.AuthorizedPickupNames ?? "")
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(ChildRegistration.CleanName).ToArray();
        if (pickupNames.Length == 0)
            ModelState.AddModelError(nameof(Registration.AuthorizedPickupNames), "Enter at least one authorized pickup person.");
        if (pickupNames.Any(name => name.Length > 100 || name.Length < 2))
            ModelState.AddModelError(nameof(Registration.AuthorizedPickupNames), "Each pickup name must be 2–100 characters.");
        if (pickupNames.Distinct(StringComparer.OrdinalIgnoreCase).Count() != pickupNames.Length)
            ModelState.AddModelError(nameof(Registration.AuthorizedPickupNames), "Each authorized pickup person must be listed only once.");
        if (Registration.DateOfBirth is { } dob && dob >= DateOnly.FromDateTime(DateTime.UtcNow))
            ModelState.AddModelError(nameof(Registration.DateOfBirth), "Date of birth must be in the past.");

        if (!ModelState.IsValid)
        {
            await LoadChildrenAsync();
            return Page();
        }

        var child = new ChildRegistration
        {
            FullName = ChildRegistration.CleanName(Registration.FullName),
            DateOfBirth = Registration.DateOfBirth!.Value,
            GuardianName = guardian!.Name,
            GuardianPhone = Registration.GuardianPhone.Trim(),
            RegisteredUtc = DateTime.UtcNow,
            AuthorizedPickupPersons = pickupNames
                .Select(name => new AuthorizedPickupPerson { Name = name })
                .ToList()
        };
        return await SaveLinkAsync(child, guardian);
    }

    public async Task<IActionResult> OnPostLinkAsync(int guardianId, bool adultVerified)
    {
        if (!await Allowed(CoordinatorRole)) return Denied();
        var child = await Db.ChildRegistrations.FindAsync(ChildId);
        if (child == null) return NotFound();
        if (child.GuardianMemberId != null) return BadRequest();
        var guardian = await attendanceService.Guardians().SingleOrDefaultAsync(m => m.Id == guardianId);
        if (guardian == null || !adultVerified)
            return await ErrorAsync("Select a registered member and verify the adult guardian.", ChildId);
        child.GuardianName = guardian.Name;
        return await SaveLinkAsync(child, guardian);
    }

    private async Task<IActionResult> SaveLinkAsync(ChildRegistration child, Member guardian)
    {
        bool isNew = child.Id == 0;
        child.NameKey = ChildRegistration.KeyFor(child.FullName);
        child.GuardianMemberId = guardian.Id;
        if (isNew) Db.ChildRegistrations.Add(child);
        try
        {
            await Db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return await ErrorAsync("This registration has changed. Reload the page.", child.Id);
        }
        catch (DbUpdateException ex) when (ex.InnerException is Microsoft.Data.Sqlite.SqliteException { SqliteExtendedErrorCode: 2067 })
        {
            return await ErrorAsync(Duplicate, isNew ? null : child.Id);
        }
        Notice = isNew ? $"{child.FullName} was registered." : "Guardian account linked.";
        return RedirectToPage(new { childId = child.Id });
    }

    public async Task<IActionResult> OnPostCheckInAsync()
    {
        if (!await Allowed(CoordinatorRole)) return Denied();
        var result = await attendanceService.CheckInAsync(ChildId, Users.GetUserId(User));
        if (result == AttendanceResult.Success)
        {
            var checkedIn = await Db.ChildAttendanceRecords.AsNoTracking()
                .Where(x => x.ChildRegistrationId == ChildId && x.CheckOutUtc == null)
                .Select(x => x.CheckInUtc)
                .SingleAsync();
            Notice = $"Check-in recorded at {checkedIn:MMM d, yyyy HH:mm} UTC.";
            return RedirectToPage(new { childId = ChildId });
        }

        ModelState.AddModelError("", MessageFor(result));
        await LoadChildrenAsync(ChildId);
        return Page();
    }

    private async Task<IActionResult> ErrorAsync(string message, int? id)
    {
        ModelState.AddModelError("", message);
        await LoadChildrenAsync(id);
        return Page();
    }

    public async Task<IActionResult> OnPostCheckOutAsync(int visitId, bool identityVerified)
    {
        if (!await Allowed(CoordinatorRole)) return Denied();
        if (!identityVerified || visitId <= 0)
            return await ErrorAsync("Verify the pickup person's identity before checkout.", ChildId);
        var result = await attendanceService.CheckOutAsync(ChildId, PickupPersonId, Users.GetUserId(User),
            expectedVisitId: visitId);
        if (result == AttendanceResult.Success)
        {
            var checkedOut = await Db.ChildAttendanceRecords.AsNoTracking()
                .Where(x => x.ChildRegistrationId == ChildId && x.CheckOutUtc != null)
                .OrderByDescending(x => x.CheckInUtc)
                .Select(x => x.CheckOutUtc)
                .FirstAsync();
            Notice = $"Check-out recorded at {checkedOut:MMM d, yyyy HH:mm} UTC. Pickup by the selected authorized person was confirmed.";
            return RedirectToPage(new { childId = ChildId });
        }

        ModelState.AddModelError("", MessageFor(result));
        await LoadChildrenAsync(ChildId);
        return Page();
    }

    private async Task LoadChildrenAsync(int? childId = null)
    {
        Guardians = await attendanceService.Guardians().OrderBy(m => m.Name).ThenBy(m => m.Id).ToListAsync();
        Children = await Db.ChildRegistrations.AsNoTracking()
            .Include(x => x.AuthorizedPickupPersons.Where(p => p.ChildRegistrationId == childId))
            .Include(x => x.AttendanceRecords.Where(r => r.ChildRegistrationId == childId || r.CheckOutUtc == null))
            .AsSplitQuery()
            .OrderBy(x => x.FullName)
            .ToListAsync();
        foreach (var child in Children)
            child.AttendanceRecords = child.AttendanceRecords.OrderByDescending(x => x.CheckInUtc).ToList();
        SelectedChild = childId is null ? null : Children.SingleOrDefault(x => x.Id == childId);
    }

    private static string MessageFor(AttendanceResult result) => result switch
    {
        AttendanceResult.GuardianRequired => "Attendance requires a linked adult member account.",
        AttendanceResult.StaleVisit => "This visit has changed. Reload and verify the current visit.",
        AttendanceResult.UnauthorizedCoordinator => "Only a childcare coordinator can manage attendance.",
        AttendanceResult.ChildNotRegistered => "This child is not registered, so attendance cannot be recorded.",
        AttendanceResult.AlreadyCheckedIn => "This child is already checked in.",
        AttendanceResult.NotCheckedIn => "This child has not been checked in.",
        AttendanceResult.AlreadyCheckedOut => "This attendance session has already been checked out.",
        AttendanceResult.UnauthorizedPickup => "Choose a pickup person authorized for this child.",
        _ => "Attendance could not be recorded."
    };
}
