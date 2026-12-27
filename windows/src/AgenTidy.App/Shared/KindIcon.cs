using AgenTidy.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AgenTidy.App;

/// The 3D key for one kind of configuration.
public sealed partial class KindIcon : UserControl
{
    public KindIcon(AssetKind kind, double size = 40)
    {
        IsTabStop = false;
        VerticalAlignment = VerticalAlignment.Center;
        Content = Picture.Image($"Art/kind-{kind.RawValue}", size, size);
        this.Silent();
    }
}
