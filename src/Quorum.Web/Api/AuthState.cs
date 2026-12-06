using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;

namespace Quorum.Web.Api;

/// <summary>
/// Who is signed in on this browser tab. Scoped, so each Blazor circuit has its own.
/// The token is also kept in session storage (encrypted by the server) so a refresh does not sign the user out.
/// </summary>
public sealed class AuthState(ProtectedSessionStorage storage)
{
    private const string StorageKey = "quorum.token";

    public string? Token { get; private set; }

    public Persona? Me { get; private set; }

    /// <summary>False until the stored token has been checked, so pages do not flash the wrong screen.</summary>
    public bool Ready { get; private set; }

    public bool SignedIn => Me is not null;

    public bool IsHiringManager => Me?.Role == "HiringManager";

    /// <summary>Raised after signing in or out, and when the stored sign-in has been checked.</summary>
    public event Action? Changed;

    public async Task<string?> LoadStoredTokenAsync()
    {
        var stored = await storage.GetAsync<string>(StorageKey);
        return stored.Success ? stored.Value : null;
    }

    /// <summary>Lets API calls authenticate before <see cref="Me"/> is known.</summary>
    public void UseToken(string token) => Token = token;

    public async Task SignInAsync(string token, Persona me)
    {
        (Token, Me, Ready) = (token, me, true);
        await storage.SetAsync(StorageKey, token);
        Changed?.Invoke();
    }

    public async Task SignOutAsync()
    {
        (Token, Me, Ready) = (null, null, true);
        try
        {
            await storage.DeleteAsync(StorageKey);
        }
        catch (InvalidOperationException)
        {
            // The circuit is gone, so there is no browser left to clear.
        }

        Changed?.Invoke();
    }
}
