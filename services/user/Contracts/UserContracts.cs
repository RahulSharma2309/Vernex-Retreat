namespace User.Service.Contracts;

// ── Internal (Auth Service → User Service) ────────────────────────────────────

public sealed record CreateUserRequest(
    string UserId,
    string FullName,
    string Email,
    string PhoneNumber,
    string? Address);

// ── Public DTO ────────────────────────────────────────────────────────────────

public sealed record UserDto(
    Guid Id,
    string Email,
    string FullName,
    string? Phone,
    string? Address,
    string Role,
    string Status);

public sealed record UpdateUserRequest(string? FullName, string? Phone, string? Address);

public sealed record PhoneExistsResponse(bool Exists);

// ── Address ──────────────────────────────────────────────────────────────────

public sealed record AddressDto(
    Guid Id,
    string Line1,
    string? Line2,
    string City,
    string State,
    string Country,
    string Zip,
    bool IsDefault);

public sealed record CreateAddressRequest(
    string Line1,
    string? Line2,
    string City,
    string State,
    string Country,
    string Zip,
    bool IsDefault);

public sealed record UpdateAddressRequest(
    string? Line1,
    string? Line2,
    string? City,
    string? State,
    string? Country,
    string? Zip,
    bool? IsDefault);
