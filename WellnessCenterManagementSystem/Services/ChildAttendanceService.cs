using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using WellnessCenterManagementSystem.Data;
using WellnessCenterManagementSystem.Models;

namespace WellnessCenterManagementSystem.Services;

public enum AttendanceResult
{
    Success,
    UnauthorizedCoordinator,
    ChildNotRegistered,
    GuardianRequired,
    StaleVisit,
    AlreadyCheckedIn,
    NotCheckedIn,
    AlreadyCheckedOut,
    UnauthorizedPickup
}

public sealed class ChildAttendanceService(
    ApplicationDbContext db,
    UserManager<ApplicationUser> users,
    TimeProvider timeProvider)
{
    // A guardian needs a linked customer login, independent of paid plan status.
    internal IQueryable<Member> Guardians() =>
        db.Members.AsNoTracking().Where(m => m.IdentityUserId != null &&
            !db.Employees.Any(e => e.IdentityUserId == m.IdentityUserId) &&
            db.UserRoles.Any(link => link.UserId == m.IdentityUserId &&
                db.Roles.Any(role => role.Id == link.RoleId && role.NormalizedName == "MEMBER")));

    private async Task<AttendanceResult> ValidateChildAsync(int id, CancellationToken token)
    {
        var child = await db.ChildRegistrations.AsNoTracking()
            .Where(c => c.Id == id).Select(c => new { c.GuardianMemberId }).SingleOrDefaultAsync(token);
        if (child == null) return AttendanceResult.ChildNotRegistered;
        return child.GuardianMemberId != null && await Guardians().AnyAsync(m => m.Id == child.GuardianMemberId, token)
            ? AttendanceResult.Success : AttendanceResult.GuardianRequired;
    }

    public async Task<AttendanceResult> CheckInAsync(
        int childId,
        string? actorId,
        CancellationToken cancellationToken = default)
    {
        if (!await IsCoordinatorAsync(actorId)) return AttendanceResult.UnauthorizedCoordinator;
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var validation = await ValidateChildAsync(childId, cancellationToken);
        if (validation != AttendanceResult.Success) return validation;

        if (await db.ChildAttendanceRecords.AnyAsync(
                x => x.ChildRegistrationId == childId && x.CheckOutUtc == null, cancellationToken))
            return AttendanceResult.AlreadyCheckedIn;

        db.ChildAttendanceRecords.Add(new ChildAttendanceRecord
        {
            ChildRegistrationId = childId,
            CheckedInByUserId = actorId,
            CheckInUtc = timeProvider.GetUtcNow().UtcDateTime
        });

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
            return AttendanceResult.Success;
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            if (await db.ChildAttendanceRecords.AnyAsync(
                    x => x.ChildRegistrationId == childId && x.CheckOutUtc == null, cancellationToken))
                return AttendanceResult.AlreadyCheckedIn;
            throw;
        }
    }

    public async Task<AttendanceResult> CheckOutAsync(
        int childId,
        int pickupPersonId,
        string? actorId,
        CancellationToken cancellationToken = default, int? expectedVisitId = null)
    {
        if (!await IsCoordinatorAsync(actorId)) return AttendanceResult.UnauthorizedCoordinator;
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var validation = await ValidateChildAsync(childId, cancellationToken);
        if (validation != AttendanceResult.Success) return validation;

        var pickupPerson = await db.AuthorizedPickupPersons.AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Id == pickupPersonId && x.ChildRegistrationId == childId,
                cancellationToken);
        if (pickupPerson == null) return AttendanceResult.UnauthorizedPickup;

        var attendance = await db.ChildAttendanceRecords.SingleOrDefaultAsync(
            x => x.ChildRegistrationId == childId && x.CheckOutUtc == null,
            cancellationToken);
        if (attendance == null)
        {
            return await db.ChildAttendanceRecords.AnyAsync(
                x => x.ChildRegistrationId == childId && x.CheckOutUtc != null,
                cancellationToken)
                ? AttendanceResult.AlreadyCheckedOut
                : AttendanceResult.NotCheckedIn;
        }

        if (expectedVisitId.HasValue && attendance.Id != expectedVisitId.Value)
            return AttendanceResult.StaleVisit;
        attendance.CheckedOutByUserId = actorId;
        attendance.CheckOutUtc = timeProvider.GetUtcNow().UtcDateTime;
        attendance.AuthorizedPickupPersonId = pickupPerson.Id;
        attendance.PickedUpByName = pickupPerson.Name;
        attendance.Version = Guid.NewGuid();

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
            return AttendanceResult.Success;
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            var checkedOut = await db.ChildAttendanceRecords.AsNoTracking()
                .AnyAsync(x => x.Id == attendance.Id && x.CheckOutUtc != null, cancellationToken);
            if (checkedOut) return AttendanceResult.AlreadyCheckedOut;
            throw;
        }
    }

    private async Task<bool> IsCoordinatorAsync(string? actorId)
    {
        if (string.IsNullOrWhiteSpace(actorId)) return false;
        var actor = await users.FindByIdAsync(actorId);
        return actor != null
            && !await users.IsLockedOutAsync(actor)
            && await users.IsInRoleAsync(actor, StaffRoles.ChildcareCoordinator);
    }
}
