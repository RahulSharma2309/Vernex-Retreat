namespace User.Service.Entities;

public sealed class UserAddress
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string Line1 { get; set; } = string.Empty;
    public string? Line2 { get; set; }
    public string City { get; set; } = string.Empty;
    public string State { get; set; } = string.Empty;
    public string Country { get; set; } = string.Empty;
    public string Zip { get; set; } = string.Empty;
    public bool IsDefault { get; set; }
}
