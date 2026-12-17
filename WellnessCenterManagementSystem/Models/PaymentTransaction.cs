namespace WellnessCenterManagementSystem.Models;

public enum PaymentTransactionStatus
{
    PendingReview = 1,
    Approved = 2,
    Declined = 3,
    Failed = 4,
    Denied = 5,
    Cancelled = 6
}

public enum PaymentDecision
{
    Approve = 1,
    Decline = 2,
    Fail = 3,
    Deny = 4
}

public class PaymentTransaction
{
    public int Id { get; set; }
    public int MemberId { get; set; }
    public Member Member { get; set; } = null!;
    public int? MembershipId { get; set; }
    public Membership? Membership { get; set; }
    public int? AppointmentId { get; set; }
    public Appointment? Appointment { get; set; }
    public MembershipSubscription? Subscription { get; set; }
    public decimal Amount { get; set; }
    public string Purpose { get; set; } = string.Empty;
    public string? OutcomeMessage { get; set; }
    public PaymentTransactionStatus Status { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;
    public DateTime CreatedUtc { get; set; }
    public string? ProcessedByIdentityUserId { get; set; }
    public DateTime? ProcessedUtc { get; set; }
    public string? MockPaymentReference { get; set; }
    public string? ReceiptReference { get; set; }
}
