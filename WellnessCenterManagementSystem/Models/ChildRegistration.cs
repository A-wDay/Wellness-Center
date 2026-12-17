namespace WellnessCenterManagementSystem.Models;

public class ChildRegistration
{
    public int Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public DateOnly DateOfBirth { get; set; }
    public string GuardianName { get; set; } = string.Empty;
    public string GuardianPhone { get; set; } = string.Empty;
    public DateTime RegisteredUtc { get; set; }
    public ICollection<AuthorizedPickupPerson> AuthorizedPickupPersons { get; set; } = new List<AuthorizedPickupPerson>();
    public ICollection<ChildAttendanceRecord> AttendanceRecords { get; set; } = new List<ChildAttendanceRecord>();
}
