namespace WellnessCenterManagementSystem.Models;

public class ServiceOffering
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public string PriceUnit { get; set; } = string.Empty;
    public int? DurationMinutes { get; set; }
    public string? OperatingHours { get; set; }
    public bool RequiresMembership { get; set; }
    public bool IncludedWithMembership { get; set; }
    public bool IsAppointmentBookable { get; set; }
    public bool IsActive { get; set; } = true;
    public ICollection<Appointment> Appointments { get; set; } = new List<Appointment>();
}