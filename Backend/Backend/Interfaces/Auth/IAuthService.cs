using Backend.DTOs.Auth;

namespace Backend.Interfaces.Auth;

public interface IAuthService
{
    Task<AuthResponseDto> VerifyRegistrationAsync(Guid challengeId, string code, CancellationToken cancellationToken);
    Task<AuthResponseDto> VerifyLoginAsync(Guid challengeId, string code, CancellationToken cancellationToken);
    Task<AuthResponseDto> GoogleLoginAsync(Backend.Services.Auth.GoogleIdentity identity, string? registrationRole, string? companyName, string? existingPassword, CancellationToken cancellationToken);
    Task<AuthResponseDto> RegisterAsync(
        RegisterRequestDto request,
        CancellationToken cancellationToken);


    Task<AuthResponseDto> LoginAsync(
        LoginRequestDto request,
        CancellationToken cancellationToken);


    Task<AuthResponseDto> RefreshAsync(
        string refreshToken,
        CancellationToken cancellationToken);


    Task RevokeRefreshTokenAsync(
        string refreshToken,
        CancellationToken cancellationToken);
}
