namespace WellnessCenterManagementSystem.Models;

public class ClassOrEvent
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string ActivityType { get; set; } = string.Empty;
    public int EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;
    public int FacilityId { get; set; }
    public Facility Facility { get; set; } = null!;
    public DateTime StartsAt { get; set; }
    public DateTime EndsAt { get; set; }
    public int Capacity { get; set; }
    public string Status { get; set; } = string.Empty;
    public bool RequiresMembership { get; set; }
    public ICollection<ClassRegistration> Registrations { get; set; } = new List<ClassRegistration>();
}
