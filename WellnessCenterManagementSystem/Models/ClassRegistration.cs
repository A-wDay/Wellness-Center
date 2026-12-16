namespace WellnessCenterManagementSystem.Models;

public class ClassRegistration
{
    public int Id { get; set; }
    public int MemberId { get; set; }
    public Member Member { get; set; } = null!;
    public int ClassOrEventId { get; set; }
    public ClassOrEvent ClassOrEvent { get; set; } = null!;
    public DateTime RegisteredAt { get; set; }
    public string Status { get; set; } = string.Empty;
}
