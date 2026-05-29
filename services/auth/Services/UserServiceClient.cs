using System.Net.Http.Json;
using Auth.Service.Contracts;

namespace Auth.Service.Services;

public sealed class UserServiceClient(HttpClient http, ILogger<UserServiceClient> logger)
{
    /// <summary>
    /// Check if a phone number already exists in the User service.
    /// MANDATORY — if this call fails, registration must be aborted (503).
    /// </summary>
    public async Task<bool> PhoneExistsAsync(string phoneNumber, CancellationToken ct)
    {
        try
        {
            var response = await http.GetFromJsonAsync<PhoneExistsResponse>(
                $"/users/phone-exists/{Uri.EscapeDataString(phoneNumber)}", ct);
            return response?.Exists ?? false;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "User service unavailable during phone-exists check for {Phone}", phoneNumber);
            throw new UserServiceUnavailableException("User service is unavailable. Please try again later.");
        }
    }

    /// <summary>
    /// Create the user profile in User service.
    /// Called after auth user is persisted; on failure the caller must roll back the auth user.
    /// </summary>
    public async Task<CreateUserProfileResponse> CreateUserProfileAsync(
        CreateUserProfileRequest request,
        CancellationToken ct)
    {
        try
        {
            var response = await http.PostAsJsonAsync("/users", request, ct);

            if (response.StatusCode == System.Net.HttpStatusCode.Conflict)
            {
                var body = await response.Content.ReadAsStringAsync(ct);
                throw new DuplicateProfileException(body);
            }

            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync(ct);
                throw new InvalidOperationException($"User service error ({(int)response.StatusCode}): {body}");
            }

            return await response.Content.ReadFromJsonAsync<CreateUserProfileResponse>(ct)
                ?? throw new InvalidOperationException("Empty response from user service.");
        }
        catch (DuplicateProfileException)
        {
            throw;
        }
        catch (Exception ex) when (ex is not InvalidOperationException)
        {
            logger.LogError(ex, "User service unavailable during profile creation");
            throw new UserServiceUnavailableException("User service is unavailable. Please try again later.");
        }
    }
}

public sealed class UserServiceUnavailableException(string message) : Exception(message);
public sealed class DuplicateProfileException(string message) : Exception(message);
