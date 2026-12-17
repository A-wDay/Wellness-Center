using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WellnessCenterManagementSystem.Data;
using WellnessCenterManagementSystem.Models;
using WellnessCenterManagementSystem.Services;

namespace WellnessCenterManagementSystem.Pages;

public sealed class PaymentsModel(
    ApplicationDbContext db,
    Microsoft.AspNetCore.Identity.UserManager<ApplicationUser> users,
    PaymentProcessingService paymentProcessingService,
    TimeProvider timeProvider) : StaffPage(db, users)
{
    public List<PaymentTransaction> MembershipRequests { get; private set; } = [];
    public List<Appointment> OutstandingAppointments { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        if (!await Allowed(StaffRoles.Desk))
        {
            return Denied();
        }

        await LoadPaymentsAsync(cancellationToken);
        return Page();
    }

    public async Task<IActionResult> OnPostMembershipAsync(
        int id,
        PaymentDecision decision,
        CancellationToken cancellationToken)
    {
        if (!await Allowed(StaffRoles.Desk))
        {
            return Denied();
        }

        var employeeUserId = Users.GetUserId(User);
        if (employeeUserId is null)
        {
            return Challenge();
        }

        try
        {
            var today = DateOnly.FromDateTime(timeProvider.GetLocalNow().DateTime);
            var result = await paymentProcessingService.ReviewMembershipPurchaseAsync(
                id,
                employeeUserId,
                decision,
                today,
                cancellationToken);
            Notice = GetNotice(result.Status);
            return RedirectToPage();
        }
        catch (DbUpdateException)
        {
            Notice = "The membership payment could not be recorded. Refresh and check its current status before trying again.";
            return RedirectToPage();
        }
    }

    public async Task<IActionResult> OnPostAppointmentAsync(
        int appointmentId,
        PaymentDecision decision,
        string idempotencyKey,
        CancellationToken cancellationToken)
    {
        if (!await Allowed(StaffRoles.Desk))
        {
            return Denied();
        }

        var employeeUserId = Users.GetUserId(User);
        if (employeeUserId is null)
        {
            return Challenge();
        }

        try
        {
            var result = await paymentProcessingService.ProcessAppointmentPaymentAsync(
                appointmentId,
                employeeUserId,
                decision,
                idempotencyKey,
                cancellationToken);
            Notice = GetNotice(result.Status);
            return RedirectToPage();
        }
        catch (DbUpdateException)
        {
            Notice = "The appointment payment could not be recorded. Refresh and check its current status before trying again.";
            return RedirectToPage();
        }
    }

    private async Task LoadPaymentsAsync(CancellationToken cancellationToken)
    {
        MembershipRequests = (await paymentProcessingService
            .GetPendingMembershipPurchasesAsync(cancellationToken)).ToList();
        OutstandingAppointments = (await paymentProcessingService
            .GetOutstandingAppointmentsAsync(cancellationToken)).ToList();
    }

    private static string GetNotice(PaymentOperationStatus status) => status switch
    {
        PaymentOperationStatus.Approved => "Payment approved and recorded.",
        PaymentOperationStatus.Declined => "Payment declined and recorded. The membership remains inactive or the appointment unpaid.",
        PaymentOperationStatus.Failed => "Payment failure recorded. The membership remains inactive or the appointment unpaid.",
        PaymentOperationStatus.Denied => "Purchase request denied. The membership remains inactive.",
        PaymentOperationStatus.AlreadyActive => "This member already has an active membership; no new membership was created.",
        PaymentOperationStatus.AlreadyProcessed => "This item was already processed; no duplicate payment was created.",
        PaymentOperationStatus.NotAuthorized => "Only an active front-desk employee may process payments.",
        PaymentOperationStatus.NotFound => "The payment request or appointment could not be found.",
        PaymentOperationStatus.ChargeUnavailable => "This charge is no longer available for payment.",
        PaymentOperationStatus.PlanUnavailable => "The membership plan is no longer available; no membership was activated.",
        PaymentOperationStatus.IdempotencyConflict => "This request key belongs to a different payment attempt.",
        _ => "The payment request could not be processed."
    };
}
