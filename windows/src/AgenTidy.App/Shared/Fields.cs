using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AgenTidy.App;

/// Text fields in sheets, sized to match the buttons, ticks and switches.
public static class Fields
{
    public static TextBox Text(string name, string prompt, string text, Action<string> changed)
    {
        var field = new TextBox { PlaceholderText = prompt, Text = text };
        field.TextChanged += (_, _) => changed(field.Text);
        return Large(field, name);
    }

    public static PasswordBox Secret(string name, string prompt, string text, Action<string> changed)
    {
        var field = new PasswordBox { PlaceholderText = prompt, Password = text };
        field.PasswordChanged += (_, _) => changed(field.Password);
        return Large(field, name);
    }

    public static CheckBox Tick(FrameworkElement? label, string name, bool isOn, Action<bool> changed)
    {
        var tick = new CheckBox { Content = label, IsChecked = isOn, MinWidth = 0, HorizontalAlignment = HorizontalAlignment.Stretch };
        tick.Click += (_, _) => changed(tick.IsChecked == true);
        return tick.Named(name);
    }

    /// Without the words "On" and "Off" beside it.
    public static ToggleSwitch Switch(string name, Action<bool> changed)
    {
        var toggle = new ToggleSwitch { OnContent = "", OffContent = "", MinWidth = 0, Width = 44 };
        toggle.Toggled += (_, _) => changed(toggle.IsOn);
        return toggle.Named(name);
    }

    private static T Large<T>(T field, string name) where T : Control
    {
        field.FontSize = 16;
        field.MinHeight = 44;
        field.Padding = new Thickness(14, 10, 10, 10);
        field.CornerRadius = new CornerRadius(8);
        field.HorizontalAlignment = HorizontalAlignment.Stretch;
        return field.Named(name);
    }
}
