namespace AgenTidy.Core;

/// <summary>The user's own API keys, in the Credential Manager of this PC.</summary>
public sealed class APIKeys(Launch launch)
{
    private const string Saved = "providers with a key";
    private const string Last = "last provider";

    /// <summary>Known without opening the keys.</summary>
    public IReadOnlyList<APIProvider> Providers
    {
        get
        {
            var names = launch.Settings.Texts(Saved) ?? [];
            return [.. APIProvider.AllCases.Where(provider => names.Contains(provider.RawValue))];
        }
    }

    /// <summary>The one used most recently, or another one when its key is gone.</summary>
    public APIProvider? Current
    {
        get
        {
            var providers = Providers;
            if (APIProvider.FromRawValue(launch.Settings.Text(Last)) is { } last && providers.Contains(last)) return last;
            return providers.Count > 0 ? providers[0] : null;
        }
    }

    public string? this[APIProvider provider] => Keychain(provider).Read();

    /// <summary>False when Windows didn't take it.</summary>
    public bool Save(string key, APIProvider provider)
    {
        if (!Keychain(provider).Save(key)) return false;
        Note(Providers.Append(provider));
        Use(provider);
        return true;
    }

    public void Use(APIProvider provider) => launch.Settings.Set(Last, provider.RawValue);

    public void Remove(APIProvider provider)
    {
        Keychain(provider).Delete();
        Note(Providers.Where(other => other != provider));
    }

    private void Note(IEnumerable<APIProvider> providers) => launch.Settings.Set(Saved, providers.Distinct().Select(provider => provider.RawValue));
    private Keychain Keychain(APIProvider provider) => new(Core.Keychain.ApiKey, provider.RawValue, launch);
}
