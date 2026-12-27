namespace AgenTidy.Core;

public enum APIProvider { Claude, OpenAI, Gemini }

public static class APIProviderDetails
{
    private static readonly APIProvider[] all = Enum.GetValues<APIProvider>();

    extension(APIProvider)
    {
        public static IReadOnlyList<APIProvider> AllCases => all;

        public static APIProvider? FromRawValue(string? value) => all.Where(provider => provider.RawValue == value).Select(provider => (APIProvider?)provider).FirstOrDefault();
    }

    extension(APIProvider provider)
    {
        public string RawValue => provider switch { APIProvider.Claude => "claude", APIProvider.OpenAI => "openAI", _ => "gemini" };

        public string Name => provider switch { APIProvider.Claude => "Claude", APIProvider.OpenAI => "OpenAI", _ => "Gemini" };

        public string Company => provider switch { APIProvider.Claude => "Anthropic", APIProvider.OpenAI => "OpenAI", _ => "Google" };

        /// <summary>Where to make a key.</summary>
        public Uri KeyPage => new(provider switch
        {
            APIProvider.Claude => "https://platform.claude.com/keys/api-keys",
            APIProvider.OpenAI => "https://platform.openai.com/api-keys",
            _ => "https://aistudio.google.com/api-keys"
        });
    }
}
