namespace WellnessCenterManagementSystem.Models;

public class ChildAttendanceRecord
{
    public int Id { get; set; }
    public int ChildRegistrationId { get; set; }
    public ChildRegistration ChildRegistration { get; set; } = null!;
    public string? CheckedInByUserId { get; set; }
    public string? CheckedOutByUserId { get; set; }
    public DateTime CheckInUtc { get; set; }
    public DateTime? CheckOutUtc { get; set; }
    public int? AuthorizedPickupPersonId { get; set; }
    public string PickedUpByName { get; set; } = string.Empty;
    public Guid Version { get; set; } = Guid.NewGuid();
}
