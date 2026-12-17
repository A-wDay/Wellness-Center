namespace WellnessCenterManagementSystem.Models;

public enum MembershipSubscriptionStatus
{
    Active = 1,
    Expired = 2,
    Cancelled = 3
}

public class MembershipSubscription
{
    public int Id { get; set; }
    public int MemberId { get; set; }
    public Member Member { get; set; } = null!;
    public int MembershipId { get; set; }
    public Membership Membership { get; set; } = null!;
    public int? PaymentTransactionId { get; set; }
    public PaymentTransaction? PaymentTransaction { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public MembershipSubscriptionStatus Status { get; set; } = MembershipSubscriptionStatus.Active;

    public bool IsActiveOn(DateOnly date) =>
        Status == MembershipSubscriptionStatus.Active &&
        StartDate <= date &&
        date <= EndDate;
}
