namespace PodajDalej.Api.Auth;

public sealed record UserResponse(string Id, string Email, string Username);

public sealed record LoginResponse(UserResponse User, string AccessToken);

public sealed record RefreshResponse(string AccessToken);
