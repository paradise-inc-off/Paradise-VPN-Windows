using System.Text.Json;
using ParadiseVPN.Core.Models;
using Windows.Security.Credentials;

namespace ParadiseVPN.Core.Security;

internal interface ISessionStore
{
    StoredSession? Load();
    void Save(StoredSession session);
    void Clear();
}

public sealed class TokenVault : ISessionStore
{
    private const string Resource = "ParadiseVPN.Session";
    private const string LegacyUsername = "current";
    private const string EntryPrefix = "session-";
    private readonly PasswordVault _vault = new();

    public StoredSession? Load()
    {
        foreach (var credential in Entries().OrderByDescending(entry => entry.UserName.StartsWith(EntryPrefix, StringComparison.Ordinal))
            .ThenByDescending(entry => entry.UserName, StringComparer.Ordinal))
        {
            try
            {
                credential.RetrievePassword();
                var session = JsonSerializer.Deserialize<StoredSession>(credential.Password);
                if (session is not null && !string.IsNullOrWhiteSpace(session.AccessToken) &&
                    !string.IsNullOrWhiteSpace(session.RefreshToken)) return session;
            }
            catch { }
        }
        return null;
    }

    public void Save(StoredSession session)
    {
        var previous = Entries();
        var username = $"{EntryPrefix}{DateTimeOffset.UtcNow.UtcTicks:D19}-{Guid.NewGuid():N}";
        _vault.Add(new PasswordCredential(Resource, username, JsonSerializer.Serialize(session)));
        foreach (var credential in previous) Remove(credential);
    }

    public void Clear()
    {
        foreach (var credential in Entries()) Remove(credential);
    }

    private PasswordCredential[] Entries()
    {
        try
        {
            return _vault.FindAllByResource(Resource).Where(entry => entry.UserName == LegacyUsername ||
                entry.UserName.StartsWith(EntryPrefix, StringComparison.Ordinal)).ToArray();
        }
        catch { return []; }
    }

    private void Remove(PasswordCredential credential)
    {
        try { _vault.Remove(credential); }
        catch { }
    }
}
