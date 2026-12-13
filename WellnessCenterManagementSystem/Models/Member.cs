namespace WellnessCenterManagementSystem.Models;

public class Member
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public int? MembershipId { get; set; }
    public Membership? Membership { get; set; }
    public ICollection<Appointment> Appointments { get; set; } = new List<Appointment>();
}
