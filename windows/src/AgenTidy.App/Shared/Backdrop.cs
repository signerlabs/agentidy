using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace AgenTidy.App;

/// The deep green light that fills the whole window, behind the sidebar and every page.
/// The picture is made by scripts/make-assets.swift: XAML has no mesh gradient.
public sealed partial class Backdrop : UserControl
{
    public Backdrop()
    {
        IsTabStop = false;
        var picture = Picture.Image("Backdrop");
        picture.Stretch = Stretch.Fill;
        Content = new Grid { Background = Palette.Panel, Children = { picture } };
        this.Silent();
        void Follow() => picture.Visibility = Palette.IsContrast ? Visibility.Collapsed : Visibility.Visible;
        Follow();
        Palette.Changed += Follow;
    }
}
