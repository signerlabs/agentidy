using AgenTidy.Core;

namespace AgenTidy.App;

/// The overview sits on the green window. Opening a tile lays the review panel over it.
public sealed partial class CheckupView : LiveView
{
    public CheckupView() =>
        Content = Part(() => Store.CheckupTab is not null, isReviewing => isReviewing ? MainView.Panel(new ReviewView()).FadeIn(0.2) : new CheckupOverview());
}
