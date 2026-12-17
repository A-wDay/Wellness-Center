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
    public async Task<AttendanceResult> CheckInAsync(
        int childId,
        string? actorId,
        CancellationToken cancellationToken = default)
    {
        if (!await IsCoordinatorAsync(actorId)) return AttendanceResult.UnauthorizedCoordinator;
        if (!await db.ChildRegistrations.AnyAsync(x => x.Id == childId, cancellationToken))
            return AttendanceResult.ChildNotRegistered;

        if (await db.ChildAttendanceRecords.AnyAsync(
                x => x.ChildRegistrationId == childId && x.CheckOutUtc == null, cancellationToken))
            return AttendanceResult.AlreadyCheckedIn;

        db.ChildAttendanceRecords.Add(new ChildAttendanceRecord
        {
            ChildRegistrationId = childId,
            CheckInUtc = timeProvider.GetUtcNow().UtcDateTime
        });

        try
        {
            await db.SaveChangesAsync(cancellationToken);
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
        CancellationToken cancellationToken = default)
    {
        if (!await IsCoordinatorAsync(actorId)) return AttendanceResult.UnauthorizedCoordinator;
        var childExists = await db.ChildRegistrations.AnyAsync(x => x.Id == childId, cancellationToken);
        if (!childExists) return AttendanceResult.ChildNotRegistered;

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

        attendance.CheckOutUtc = timeProvider.GetUtcNow().UtcDateTime;
        attendance.AuthorizedPickupPersonId = pickupPerson.Id;
        attendance.PickedUpByName = pickupPerson.Name;
        attendance.Version = Guid.NewGuid();

        try
        {
            await db.SaveChangesAsync(cancellationToken);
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
