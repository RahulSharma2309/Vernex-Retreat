using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Auth.Service.Contracts;
using Auth.Service.Entities;
using Microsoft.IdentityModel.Tokens;

namespace Auth.Service.Services;

public sealed class JwtOptions
{
    public string Secret { get; set; } = string.Empty;
    public string Issuer { get; set; } = "vernex-retreat";
    public string Audience { get; set; } = "vernex-retreat";
    /// <summary>6 hours per spec.</summary>
    public int AccessTokenMinutes { get; set; } = 360;
    public int RefreshTokenDays { get; set; } = 14;
    public int PasswordResetTokenMinutes { get; set; } = 60;
}

public sealed class JwtTokenService(JwtOptions options)
{
    public int AccessTokenSeconds => options.AccessTokenMinutes * 60;
    public int RefreshTokenDays => options.RefreshTokenDays;
    public int PasswordResetTokenMinutes => options.PasswordResetTokenMinutes;

    /// <summary>
    /// Issues JWT access token with claims: userId (Guid), email, fullName.
    /// Returns the spec login response shape: { token, expiresIn, userId, email }.
    /// </summary>
    public LoginResponse IssueLoginResponse(AuthCredential credential)
    {
        var token = CreateAccessToken(credential);
        return new LoginResponse(
            Token: token,
            ExpiresIn: AccessTokenSeconds,
            UserId: credential.UserId.ToString(),
            Email: credential.Email);
    }

    public string CreateAccessToken(AuthCredential credential)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.Secret));
        var signingCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, credential.UserId.ToString()),
            new Claim(JwtRegisteredClaimNames.Email, credential.Email),
            new Claim("fullName", credential.FullName),
            new Claim(ClaimTypes.NameIdentifier, credential.UserId.ToString())
        };

        var token = new JwtSecurityToken(
            issuer: options.Issuer,
            audience: options.Audience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(options.AccessTokenMinutes),
            signingCredentials: signingCredentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public string HashToken(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    public static string GenerateSecureToken() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
}
