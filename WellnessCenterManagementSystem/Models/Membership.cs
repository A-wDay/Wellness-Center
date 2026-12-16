namespace WellnessCenterManagementSystem.Models;

public class Membership
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public string PriceUnit { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public ICollection<Member> Members { get; set; } = new List<Member>();
    public ICollection<MembershipSubscription> Subscriptions { get; set; } = new List<MembershipSubscription>();
}
