namespace WellnessCenterManagementSystem.Models;

public class Appointment
{
    public int Id { get; set; }
    public int MemberId { get; set; }
    public Member Member { get; set; } = null!;
    public int ServiceOfferingId { get; set; }
    public ServiceOffering ServiceOffering { get; set; } = null!;
    public int ProviderId { get; set; }
    public Provider Provider { get; set; } = null!;
    public DateTime StartsAt { get; set; }
    public DateTime EndsAt { get; set; }
}
