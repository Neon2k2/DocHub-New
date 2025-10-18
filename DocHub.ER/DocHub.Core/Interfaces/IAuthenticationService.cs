using DocHub.Shared.DTOs.Auth;
using DocHub.Shared.DTOs.Users;

namespace DocHub.Core.Interfaces;

public interface IAuthenticationService
{
    Task<LoginResponse> LoginAsync(LoginRequest request);
    Task<LoginResponse> RefreshTokenAsync(RefreshTokenRequest request);
    Task LogoutAsync(string userId);
    Task<bool> ValidateTokenAsync(string token);
}
