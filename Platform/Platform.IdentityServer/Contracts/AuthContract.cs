using System.ComponentModel.DataAnnotations;

namespace Platform.IdentityServer.Contracts;

public sealed record RegisterRequest(
    [Required, StringLength(50, MinimumLength = 3)] string UserName,
    [Required, EmailAddress] string Email,
    [Required] string Password);

public sealed record RegisterResponse(string Id, string UserName, string Email, bool EmailConfirmationRequired);

public sealed record LoginRequest(
    [Required] string UserNameOrEmail,
    [Required] string Password);

public sealed record UserInfo(string Id, string UserName, string? Email, IReadOnlyList<string> Roles);

public sealed record AuthResponse(string AccessToken, string TokenType, DateTime ExpiresAt, UserInfo User);

public sealed record RevokeTokenRequest(string? Token);

public sealed record VerifyEmailRequest([Required] string UserId, [Required] string Token);

public sealed record EmailRequest([Required, EmailAddress] string Email);

public sealed record ResetPasswordRequest(
    [Required, EmailAddress] string Email,
    [Required] string Token,
    [Required] string NewPassword);

public sealed record ChangePasswordRequest(
    [Required] string CurrentPassword,
    [Required] string NewPassword);

public sealed record UpdateProfileRequest(
    [StringLength(100)] string? FirstName,
    [StringLength(100)] string? LastName,
    [Phone, StringLength(30)] string? PhoneNumber);

public sealed record AssignRoleRequest([Required] string Role);

public sealed record UserDto(
    string Id, string UserName, string? Email, bool EmailConfirmed,
    string? FirstName, string? LastName, string? PhoneNumber,
    DateTime CreatedAt, bool IsLockedOut, IReadOnlyList<string> Roles);

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);
