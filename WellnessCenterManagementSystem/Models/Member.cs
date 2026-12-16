namespace WellnessCenterManagementSystem.Models;

public class Member
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? IdentityUserId { get; set; }
    public ApplicationUser? IdentityUser { get; set; }
    public int? MembershipId { get; set; }
    public Membership? Membership { get; set; }
    public ICollection<Appointment> Appointments { get; set; } = new List<Appointment>();
    public ICollection<MembershipSubscription> MembershipSubscriptions { get; set; } = new List<MembershipSubscription>();
    public ICollection<ClassRegistration> ClassRegistrations { get; set; } = new List<ClassRegistration>();
}
