namespace WellnessCenterManagementSystem.Models;

public sealed class ClientAssignment
{
    public required string SpecialistId { get; set; }
    public int MemberId { get; set; }
    public Member Member { get; set; } = null!;
}

public sealed class ClientRecord
{
    public int Id { get; set; }
    public int MemberId { get; set; }
    public required string SpecialistId { get; set; }
    public string Progress { get; set; } = "";
    public string Recommendation { get; set; } = "";
    public string WorkoutPlanTitle { get; set; } = "";
    public string WorkoutPlanDetails { get; set; } = "";
    public DateTime CreatedUtc { get; set; }
    public DateTime UpdatedUtc { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
}
