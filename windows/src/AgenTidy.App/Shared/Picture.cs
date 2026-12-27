using System.Numerics;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace AgenTidy.App;

/// One of the 3D pictures, with a soft shadow in its own shape.
public sealed partial class Picture : Grid
{
    private readonly Border shade = new();
    private readonly Image image;
    private readonly float blur, drop, opacity;
    private SpriteVisual? visual;

    public Picture(string name, double width = double.NaN, double height = double.NaN, double blur = 32, double drop = 12, double opacity = 0.3)
    {
        (this.blur, this.drop, this.opacity) = ((float)blur, (float)drop, (float)opacity);
        image = Image(name, width, height);
        Children.Add(shade);
        Children.Add(image);
        this.Silent();
        image.ImageOpened += (_, _) => Shade();
        image.SizeChanged += (_, _) => Resize();
    }

    /// A picture from the app's own folder, scaled down well.
    public static Image Image(string name, double width = double.NaN, double height = double.NaN) => new()
    {
        Source = new BitmapImage(new Uri(Path.Combine(AppContext.BaseDirectory, "Assets", name.Replace('/', '\\') + ".png"))),
        Width = width, Height = height, Stretch = Stretch.Uniform
    };

    private void Shade()
    {
        if (visual is not null) return;
        var compositor = ElementCompositionPreview.GetElementVisual(this).Compositor;
        var shadow = compositor.CreateDropShadow();
        shadow.Mask = image.GetAlphaMask();
        shadow.BlurRadius = blur;
        shadow.Offset = new Vector3(0, drop, 0);
        shadow.Opacity = opacity;
        shadow.Color = Microsoft.UI.Colors.Black;
        visual = compositor.CreateSpriteVisual();
        visual.Shadow = shadow;
        ElementCompositionPreview.SetElementChildVisual(shade, visual);
        Resize();
    }

    private void Resize()
    {
        if (visual is null) return;
        visual.Size = image.ActualSize;
        // The picture is centered when it doesn't fill the grid.
        visual.Offset = image.ActualOffset;
    }
}
