using Microsoft.AspNetCore.Authentication;
using MusicBuddyShared;

namespace MusicBuddyWeb;

internal static class AuthenticationSession
{
    public static AuthenticationProperties CreateProperties(DateTimeOffset? expiresUtc = null) => new()
    {
        IsPersistent = true,
        ExpiresUtc = expiresUtc ?? DateTimeOffset.UtcNow.Add(AuthenticationSettings.SessionLifetime),
        AllowRefresh = false
    };
}
