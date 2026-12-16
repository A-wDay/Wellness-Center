using Microsoft.EntityFrameworkCore;
using WellnessCenterManagementSystem.Data;
using WellnessCenterManagementSystem.Models;

namespace WellnessCenterManagementSystem.Services;

public enum AppointmentBookingResult
{
    Booked,
    AccountNotLinked,
    ServiceUnavailable,
    EmployeeUnavailable,
    InvalidStartTime,
    MembershipRequired,
    MemberConflict,
    EmployeeConflict
}

public enum AppointmentCancellationResult
{
    Cancelled,
    NotFoundOrNotOwned,
    AlreadyStarted
}

public sealed class AppointmentService(
    IDbContextFactory<ApplicationDbContext> contextFactory,
    TimeProvider timeProvider)
{
    private const string BookedStatus = "Booked";
    private const string CancelledStatus = "Cancelled";

    public async Task<IReadOnlyList<Appointment>> GetAppointmentsAsync(
        string identityUserId,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await dbContext.Appointments
            .AsNoTracking()
            .Include(appointment => appointment.ServiceOffering)
            .Include(appointment => appointment.Employee)
            .Where(appointment => appointment.Member.IdentityUserId == identityUserId)
            .OrderByDescending(appointment => appointment.StartsAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<AppointmentBookingResult> BookAsync(
        string identityUserId,
        int serviceOfferingId,
        int employeeId,
        DateTime startsAt,
        CancellationToken cancellationToken = default)
    {
        var start = DateTime.SpecifyKind(startsAt, DateTimeKind.Unspecified);
        var now = DateTime.SpecifyKind(timeProvider.GetLocalNow().DateTime, DateTimeKind.Unspecified);
        if (start <= now)
        {
            return AppointmentBookingResult.InvalidStartTime;
        }

        await using var dbContext = await contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        var member = await dbContext.Members
            .SingleOrDefaultAsync(
                profile => profile.IdentityUserId == identityUserId,
                cancellationToken);
        if (member is null)
        {
            return AppointmentBookingResult.AccountNotLinked;
        }

        var service = await dbContext.ServiceOfferings
            .SingleOrDefaultAsync(
                offering =>
                    offering.Id == serviceOfferingId &&
                    offering.IsActive &&
                    offering.IsAppointmentBookable,
                cancellationToken);
        if (service?.DurationMinutes is null or <= 0)
        {
            return AppointmentBookingResult.ServiceUnavailable;
        }
        if (service.DurationMinutes.Value > (DateTime.MaxValue - start).TotalMinutes)
        {
            return AppointmentBookingResult.InvalidStartTime;
        }

        var employeeIsActive = await dbContext.Employees
            .AnyAsync(
                employee => employee.Id == employeeId && employee.Status.ToLower() == "active",
                cancellationToken);
        if (!employeeIsActive)
        {
            return AppointmentBookingResult.EmployeeUnavailable;
        }

        var end = start.AddMinutes(service.DurationMinutes.Value);
        if (service.RequiresMembership)
        {
            var serviceDate = DateOnly.FromDateTime(start);
            var hasActiveMembership = await dbContext.MembershipSubscriptions.AnyAsync(
                subscription =>
                    subscription.MemberId == member.Id &&
                    subscription.Status == MembershipSubscriptionStatus.Active &&
                    subscription.StartDate <= serviceDate &&
                    subscription.EndDate >= serviceDate,
                cancellationToken);
            if (!hasActiveMembership)
            {
                return AppointmentBookingResult.MembershipRequired;
            }
        }

        var overlapsExistingAppointment = await dbContext.Appointments.AnyAsync(
            appointment =>
                appointment.Status != CancelledStatus &&
                appointment.StartsAt < end &&
                appointment.EndsAt > start &&
                (appointment.MemberId == member.Id || appointment.EmployeeId == employeeId),
            cancellationToken);
        if (overlapsExistingAppointment)
        {
            var memberConflict = await dbContext.Appointments.AnyAsync(
                appointment =>
                    appointment.MemberId == member.Id &&
                    appointment.Status != CancelledStatus &&
                    appointment.StartsAt < end &&
                    appointment.EndsAt > start,
                cancellationToken);
            return memberConflict
                ? AppointmentBookingResult.MemberConflict
                : AppointmentBookingResult.EmployeeConflict;
        }

        var overlapsScheduledClass = await dbContext.ClassOrEvents.AnyAsync(
            activity =>
                activity.EmployeeId == employeeId &&
                activity.Status.ToLower() != CancelledStatus.ToLower() &&
                activity.StartsAt < end &&
                activity.EndsAt > start,
            cancellationToken);
        if (overlapsScheduledClass)
        {
            return AppointmentBookingResult.EmployeeConflict;
        }

        dbContext.Appointments.Add(new Appointment
        {
            MemberId = member.Id,
            ServiceOfferingId = service.Id,
            EmployeeId = employeeId,
            StartsAt = start,
            EndsAt = end,
            Status = BookedStatus,
            PaymentStatus = "NotProcessed"
        });
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return AppointmentBookingResult.Booked;
    }

    public async Task<AppointmentCancellationResult> CancelAsync(
        string identityUserId,
        int appointmentId,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        var appointment = await dbContext.Appointments
            .SingleOrDefaultAsync(
                item => item.Id == appointmentId && item.Member.IdentityUserId == identityUserId,
                cancellationToken);
        if (appointment is null || appointment.Status != BookedStatus)
        {
            return AppointmentCancellationResult.NotFoundOrNotOwned;
        }

        var now = DateTime.SpecifyKind(timeProvider.GetLocalNow().DateTime, DateTimeKind.Unspecified);
        if (appointment.StartsAt <= now)
        {
            return AppointmentCancellationResult.AlreadyStarted;
        }

        appointment.Status = CancelledStatus;
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return AppointmentCancellationResult.Cancelled;
    }
}
