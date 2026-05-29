namespace Auth.Service.Contracts;

// ── Requests ─────────────────────────────────────────────────────────────────

public sealed record RegisterRequest(
    string FullName,
    string Email,
    string PhoneNumber,
    string Password,
    string ConfirmPassword,
    string? Address);

public sealed record LoginRequest(string Email, string Password);

public sealed record RefreshRequest(string RefreshToken);

public sealed record ForgotPasswordRequest(string Email);

public sealed record ResetPasswordRequest(string Token, string NewPassword);

/// <summary>Change password for an already-logged-in user.</summary>
public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword, string ConfirmNewPassword);

// ── Responses ────────────────────────────────────────────────────────────────

/// <summary>
/// Returned by POST /auth/login — exact shape from spec.
/// { token, expiresIn (seconds), userId (Guid string), email }
/// </summary>
public sealed record LoginResponse(
    string Token,
    int ExpiresIn,
    string UserId,
    string Email);

/// <summary>
/// Returned by POST /auth/register (201 Created) — exact shape from spec.
/// { id, email, fullName }
/// </summary>
public sealed record RegisterResponse(string Id, string Email, string FullName);

/// <summary>
/// Returned by GET /auth/me — used for token validation on page load.
/// </summary>
public sealed record AuthMeResponse(string UserId, string Email, string FullName);

public sealed record MessageResponse(string Message);

// ── Internal contracts (Auth ↔ User service) ─────────────────────────────────

public sealed record CreateUserProfileRequest(
    string UserId,
    string FullName,
    string Email,
    string PhoneNumber,
    string? Address);

public sealed record CreateUserProfileResponse(string Id, string Email, string FullName);

public sealed record PhoneExistsResponse(bool Exists);
