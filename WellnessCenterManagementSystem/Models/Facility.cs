namespace WellnessCenterManagementSystem.Models;

public class Facility
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int Capacity { get; set; }
    public string Availability { get; set; } = string.Empty;
    public ICollection<ClassOrEvent> ClassOrEvents { get; set; } = new List<ClassOrEvent>();
}
