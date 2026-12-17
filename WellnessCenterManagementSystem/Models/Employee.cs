namespace WellnessCenterManagementSystem.Models;

public class Employee
{
    public int Id { get; set; }
    public string? IdentityUserId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public string Qualifications { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public ICollection<Appointment> Appointments { get; set; } = new List<Appointment>();
    public ICollection<ClassOrEvent> ClassOrEvents { get; set; } = new List<ClassOrEvent>();
}
