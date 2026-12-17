namespace WellnessCenterManagementSystem.Models;

public class ChildRegistration
{
    public int Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public DateOnly DateOfBirth { get; set; }
    // Older registrations must be linked by a coordinator before attendance resumes.
    public int? GuardianMemberId { get; set; }
    public Member? GuardianMember { get; set; }
    public string NameKey { get; set; } = string.Empty;
    public static string CleanName(string name) =>
        string.Join(" ", name.Normalize().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    public static string KeyFor(string name) => CleanName(name).ToUpperInvariant();

    public string GuardianName { get; set; } = string.Empty;
    public string GuardianPhone { get; set; } = string.Empty;
    public DateTime RegisteredUtc { get; set; }
    public ICollection<AuthorizedPickupPerson> AuthorizedPickupPersons { get; set; } = new List<AuthorizedPickupPerson>();
    public ICollection<ChildAttendanceRecord> AttendanceRecords { get; set; } = new List<ChildAttendanceRecord>();
}
