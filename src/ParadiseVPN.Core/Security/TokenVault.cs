using System.Text.Json;
using ParadiseVPN.Core.Models;
using Windows.Security.Credentials;

namespace ParadiseVPN.Core.Security;

public sealed class TokenVault
{
    private const string Resource = "ParadiseVPN.Session";
    private const string Username = "current";
    private readonly PasswordVault _vault = new();

    public StoredSession? Load()
    {
        try
        {
            var credential = _vault.Retrieve(Resource, Username);
            credential.RetrievePassword();
            return JsonSerializer.Deserialize<StoredSession>(credential.Password);
        }
        catch
        {
            return null;
        }
    }

    public void Save(StoredSession session)
    {
        Clear();
        var json = JsonSerializer.Serialize(session);
        _vault.Add(new PasswordCredential(Resource, Username, json));
    }

    public void Clear()
    {
        try
        {
            foreach (var credential in _vault.FindAllByResource(Resource))
                _vault.Remove(credential);
        }
        catch
        {
            // The vault throws when no matching credentials exist.
        }
    }
}

