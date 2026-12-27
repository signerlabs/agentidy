using System.Collections;
using Microsoft.Win32;

namespace AgenTidy.Core;

/// <summary>The variables in the registry, which System Properties shows and changes.</summary>
public sealed class UserVariables : IVariables
{
    private const string Place = "Environment";

    public IReadOnlySet<string> Names
    {
        get
        {
            // The ones AgenTidy was started with include some that Windows sets by itself.
            var names = Environment.GetEnvironmentVariables().Cast<DictionaryEntry>().Select(entry => (string)entry.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
            using var own = Registry.CurrentUser.OpenSubKey(Place);
            using var shared = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Session Manager\Environment");
            names.UnionWith(own?.GetValueNames() ?? []);
            names.UnionWith(shared?.GetValueNames() ?? []);
            return names;
        }
    }

    public string? Own(string name)
    {
        using var key = Registry.CurrentUser.OpenSubKey(Place);
        return key?.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames)?.ToString();
    }

    // These also tell Explorer, so that new Terminal windows know it.
    public void Set(string name, string value) => Environment.SetEnvironmentVariable(name, value, EnvironmentVariableTarget.User);
    public void Remove(string name) => Environment.SetEnvironmentVariable(name, null, EnvironmentVariableTarget.User);
}
