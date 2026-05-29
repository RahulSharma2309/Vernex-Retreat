using System.Text.RegularExpressions;
using Auth.Service.Contracts;
using Auth.Service.Data;
using Auth.Service.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Auth.Service.Services;

public sealed class AuthService(
    AuthDbContext db,
    JwtTokenService jwt,
    IOptions<JwtOptions> jwtOptions,
    UserServiceClient userClient,
    ILogger<AuthService> logger)
{
    private readonly JwtOptions _jwtOpts = jwtOptions.Value;

    // ── Validation regexes from spec ─────────────────────────────────────────
    private static readonly Regex EmailRegex = new(
        @"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex PhoneRegex = new(
        @"^\+?\d{10,15}$", RegexOptions.Compiled);

    private static readonly Regex PasswordStrengthRegex = new(
        @"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[^A-Za-z\d]).{8,}$", RegexOptions.Compiled);

    // ── Register ─────────────────────────────────────────────────────────────

    /// <summary>
    /// Exact flow from spec:
    /// 1. Backend validate all fields
    /// 2. Check duplicate email (local DB)
    /// 3. Check duplicate phone (MANDATORY call to User Service — 503 if unavailable)
    /// 4. Hash password
    /// 5. Create auth user
    /// 6. Create profile in User Service (rollback auth user on failure)
    /// 7. Return 201 { id, email, fullName }
    /// </summary>
    public async Task<RegisterResponse> RegisterAsync(RegisterRequest request, CancellationToken ct)
    {
        // ── Step 4a: Backend validation ───────────────────────────────────────
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(request.FullName))
            errors.Add("FullName is required.");

        var email = request.Email?.Trim().ToLowerInvariant() ?? "";
        if (string.IsNullOrWhiteSpace(email) || !EmailRegex.IsMatch(email))
            errors.Add("Email is invalid.");

        var phone = request.PhoneNumber?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(phone) || !PhoneRegex.IsMatch(phone))
            errors.Add("PhoneNumber must be 10-15 digits, optionally starting with +.");

        if (string.IsNullOrWhiteSpace(request.Password) || !PasswordStrengthRegex.IsMatch(request.Password))
            errors.Add("Password must be at least 8 characters and include uppercase, lowercase, digit, and special character.");

        if (request.Password != request.ConfirmPassword)
            errors.Add("Passwords do not match.");

        if (errors.Count > 0)
            throw new ValidationException(errors);

        // ── Step 4b: Duplicate email check ────────────────────────────────────
        if (await db.Credentials.AnyAsync(x => x.Email == email, ct))
            throw new ConflictException("Email is already registered.");

        // ── Step 4c: Duplicate phone check (MANDATORY — 503 if unavailable) ──
        bool phoneExists = await userClient.PhoneExistsAsync(phone, ct);
        if (phoneExists)
            throw new ConflictException("Phone number is already registered.");

        // ── Step 4d: Hash password ────────────────────────────────────────────
        var passwordHash = BCrypt.Net.BCrypt.HashPassword(request.Password);

        // ── Step 4e: Create auth user ─────────────────────────────────────────
        var userId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        var credential = new AuthCredential
        {
            Id = Guid.NewGuid(),
            Email = email,
            PasswordHash = passwordHash,
            FullName = request.FullName.Trim(),
            UserId = userId,
            CreatedAt = now,
            UpdatedAt = now
        };

        db.Credentials.Add(credential);
        await db.SaveChangesAsync(ct);

        // ── Step 4f: Create profile in User Service (rollback on failure) ─────
        try
        {
            await userClient.CreateUserProfileAsync(new CreateUserProfileRequest(
                UserId: userId.ToString(),
                FullName: request.FullName.Trim(),
                Email: email,
                PhoneNumber: phone,
                Address: request.Address?.Trim()), ct);
        }
        catch (DuplicateProfileException ex)
        {
            // Rollback auth user
            db.Credentials.Remove(credential);
            await db.SaveChangesAsync(ct);
            throw new ConflictException(ex.Message);
        }
        catch (Exception ex)
        {
            // Rollback auth user on any failure
            logger.LogError(ex, "Profile creation failed for {UserId} — rolling back auth user", userId);
            db.Credentials.Remove(credential);
            await db.SaveChangesAsync(ct);
            throw;
        }

        // ── Step 4g: Return 201 { id, email, fullName } ───────────────────────
        return new RegisterResponse(userId.ToString(), email, request.FullName.Trim());
    }

    // ── Login ─────────────────────────────────────────────────────────────────

    /// <summary>
    /// Returns { token, expiresIn, userId, email } per spec.
    /// Throws UserNotFoundException (→ 404) if email not found.
    /// Throws InvalidCredentialsException (→ 401) if password wrong.
    /// </summary>
    public async Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken ct)
    {
        var email = request.Email?.Trim().ToLowerInvariant() ?? "";
        var credential = await db.Credentials.SingleOrDefaultAsync(x => x.Email == email, ct);

        // 404 USER_NOT_FOUND per spec
        if (credential is null)
            throw new UserNotFoundException($"No account found with email '{request.Email}'.");

        // 401 for bad password
        if (!BCrypt.Net.BCrypt.Verify(request.Password, credential.PasswordHash))
            throw new InvalidCredentialsException("Invalid credentials.");

        credential.UpdatedAt = DateTimeOffset.UtcNow;

        // Issue and store refresh token
        var rawRefresh = JwtTokenService.GenerateSecureToken();
        db.RefreshTokens.Add(new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = credential.UserId,
            TokenHash = jwt.HashToken(rawRefresh),
            ExpiresAt = DateTimeOffset.UtcNow.AddDays(_jwtOpts.RefreshTokenDays)
        });

        await db.SaveChangesAsync(ct);

        var loginResponse = jwt.IssueLoginResponse(credential);
        return loginResponse;
    }

    // ── /auth/me ─────────────────────────────────────────────────────────────

    /// <summary>
    /// Validates the JWT (already verified by middleware) and confirms the user still exists.
    /// Returns { userId, email, fullName }.
    /// </summary>
    public async Task<AuthMeResponse> GetMeAsync(Guid userId, CancellationToken ct)
    {
        var credential = await db.Credentials.AsNoTracking()
            .SingleOrDefaultAsync(x => x.UserId == userId, ct)
            ?? throw new UserNotFoundException("User not found.");

        return new AuthMeResponse(credential.UserId.ToString(), credential.Email, credential.FullName);
    }

    // ── Logout ───────────────────────────────────────────────────────────────

    public async Task LogoutAsync(Guid userId, string? refreshToken, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(refreshToken))
        {
            var hash = jwt.HashToken(refreshToken);
            var tokens = await db.RefreshTokens
                .Where(x => x.UserId == userId && x.TokenHash == hash && x.RevokedAt == null)
                .ToListAsync(ct);
            foreach (var t in tokens)
                t.RevokedAt = DateTimeOffset.UtcNow;
        }

        await db.SaveChangesAsync(ct);
    }

    // ── Forgot password ──────────────────────────────────────────────────────

    public async Task<MessageResponse> ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken ct)
    {
        var email = request.Email?.Trim().ToLowerInvariant() ?? "";
        var credential = await db.Credentials.SingleOrDefaultAsync(x => x.Email == email, ct);

        if (credential is not null)
        {
            // Invalidate previous reset tokens for this user
            var old = await db.PasswordResetTokens
                .Where(x => x.UserId == credential.UserId && !x.IsUsed && x.ExpiresAt > DateTimeOffset.UtcNow)
                .ToListAsync(ct);
            foreach (var t in old) t.IsUsed = true;

            var rawToken = JwtTokenService.GenerateSecureToken();
            db.PasswordResetTokens.Add(new PasswordResetToken
            {
                Id = Guid.NewGuid(),
                UserId = credential.UserId,
                TokenHash = jwt.HashToken(rawToken),
                ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(_jwtOpts.PasswordResetTokenMinutes),
                IsUsed = false,
                CreatedAt = DateTimeOffset.UtcNow
            });

            await db.SaveChangesAsync(ct);

            // In a real system this goes to an email service.
            // For Sprint 2 we log it so you can use it from the console.
            logger.LogWarning("PASSWORD RESET TOKEN for {Email}: {Token}", email, rawToken);
        }

        // Always return generic OK — never reveal whether email exists
        return new MessageResponse("If that email is registered, a password reset link has been sent.");
    }

    // ── Reset password ───────────────────────────────────────────────────────

    public async Task<MessageResponse> ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Token))
            throw new ValidationException(["Reset token is required."]);

        if (string.IsNullOrWhiteSpace(request.NewPassword) || !PasswordStrengthRegex.IsMatch(request.NewPassword))
            throw new ValidationException(["Password must be at least 8 characters and include uppercase, lowercase, digit, and special character."]);

        var hash = jwt.HashToken(request.Token);
        var resetToken = await db.PasswordResetTokens
            .SingleOrDefaultAsync(x => x.TokenHash == hash && !x.IsUsed, ct);

        if (resetToken is null)
            throw new InvalidCredentialsException("Invalid or expired reset token.");

        if (resetToken.ExpiresAt < DateTimeOffset.UtcNow)
        {
            resetToken.IsUsed = true;
            await db.SaveChangesAsync(ct);
            throw new InvalidCredentialsException("Reset token has expired.");
        }

        var credential = await db.Credentials.SingleAsync(x => x.UserId == resetToken.UserId, ct);
        credential.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.NewPassword);
        credential.UpdatedAt = DateTimeOffset.UtcNow;
        resetToken.IsUsed = true;

        await db.SaveChangesAsync(ct);

        return new MessageResponse("Password has been reset successfully. Please log in with your new password.");
    }

    // ── Change password (authenticated) ──────────────────────────────────────

    public async Task<MessageResponse> ChangePasswordAsync(
        Guid userId,
        ChangePasswordRequest request,
        CancellationToken ct)
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(request.CurrentPassword))
            errors.Add("Current password is required.");

        if (string.IsNullOrWhiteSpace(request.NewPassword) || !PasswordStrengthRegex.IsMatch(request.NewPassword))
            errors.Add("New password must be at least 8 characters and include uppercase, lowercase, digit, and special character.");

        if (request.NewPassword != request.ConfirmNewPassword)
            errors.Add("New passwords do not match.");

        if (errors.Count > 0)
            throw new ValidationException(errors);

        var credential = await db.Credentials.SingleOrDefaultAsync(x => x.UserId == userId, ct)
            ?? throw new UserNotFoundException("User not found.");

        if (!BCrypt.Net.BCrypt.Verify(request.CurrentPassword, credential.PasswordHash))
            throw new InvalidCredentialsException("Current password is incorrect.");

        credential.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.NewPassword);
        credential.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);

        return new MessageResponse("Password changed successfully.");
    }

    // ── Refresh ──────────────────────────────────────────────────────────────

    public async Task<LoginResponse> RefreshAsync(string refreshToken, CancellationToken ct)
    {
        var hash = jwt.HashToken(refreshToken);
        var stored = await db.RefreshTokens
            .SingleOrDefaultAsync(x => x.TokenHash == hash && x.RevokedAt == null, ct)
            ?? throw new InvalidCredentialsException("Invalid refresh token.");

        if (stored.ExpiresAt < DateTimeOffset.UtcNow)
            throw new InvalidCredentialsException("Refresh token expired.");

        stored.RevokedAt = DateTimeOffset.UtcNow;

        var credential = await db.Credentials.SingleAsync(x => x.UserId == stored.UserId, ct);
        var rawRefresh = JwtTokenService.GenerateSecureToken();
        db.RefreshTokens.Add(new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = credential.UserId,
            TokenHash = jwt.HashToken(rawRefresh),
            ExpiresAt = DateTimeOffset.UtcNow.AddDays(_jwtOpts.RefreshTokenDays)
        });

        await db.SaveChangesAsync(ct);
        return jwt.IssueLoginResponse(credential);
    }
}

// ── Domain exceptions ─────────────────────────────────────────────────────────

public sealed class ValidationException(List<string> errors) : Exception(string.Join(" | ", errors))
{
    public List<string> Errors { get; } = errors;
}

public sealed class ConflictException(string message) : Exception(message);
public sealed class UserNotFoundException(string message) : Exception(message);
public sealed class InvalidCredentialsException(string message) : Exception(message);
