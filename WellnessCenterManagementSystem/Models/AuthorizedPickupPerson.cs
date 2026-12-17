namespace WellnessCenterManagementSystem.Models;

public class AuthorizedPickupPerson
{
    public int Id { get; set; }
    public int ChildRegistrationId { get; set; }
    public ChildRegistration ChildRegistration { get; set; } = null!;
    public string Name { get; set; } = string.Empty;
}
