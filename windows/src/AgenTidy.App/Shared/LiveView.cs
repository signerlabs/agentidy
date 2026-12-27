using AgenTidy.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace AgenTidy.App;

/// A view that follows the store. It is put together once. After that only the parts whose values changed
/// are drawn again, so focus, scrolling and typed text stay where they are.
public abstract partial class LiveView : UserControl
{
    private readonly List<Action> all = [];
    /// Where Follow adds to. While a part is being made, its own list, which goes when the part is made again.
    private List<Action> parts;

    protected LiveView()
    {
        parts = all;
        IsTabStop = false;
        Loaded += (_, _) =>
        {
            Store.Changed -= Refresh;
            Store.Changed += Refresh;
            Refresh();
        };
        Unloaded += (_, _) => Store.Changed -= Refresh;
    }

    protected static AppStore Store => App.Store;

    /// Looks at every value again. Views call it after changing something of their own.
    protected void Refresh()
    {
        Look(all);
    }

    private static void Look(List<Action> parts)
    {
        foreach (var part in parts.ToArray()) part();
    }

    /// Calls `show` now, and again whenever `read` gives another value.
    protected void Follow<T>(Func<T> read, Action<T> show)
    {
        var last = read();
        show(last);
        parts.Add(() =>
        {
            var now = read();
            if (EqualityComparer<T>.Default.Equals(now, last)) return;
            last = now;
            show(now);
        });
    }

    /// A view that is made again whenever `key` changes.
    protected ContentControl Part<T>(Func<T> key, Func<T, UIElement?> make)
    {
        var holder = new ContentControl
        {
            IsTabStop = false, HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch
        };
        List<Action> inner = [];
        Follow(key, value =>
        {
            inner.Clear();
            var outer = parts;
            parts = inner;
            var focused = FocusIn(holder);
            try { holder.Content = make(value); } finally { parts = outer; }
            // Empty parts take no room, and no spacing either.
            holder.Visibility = holder.Content is null ? Visibility.Collapsed : Visibility.Visible;
            if (focused is { } state) KeepFocus(holder, state);
        });
        parts.Add(() => Look(inner));
        return holder;
    }

    private static FocusState? FocusIn(ContentControl holder)
    {
        if (holder.XamlRoot is not { } root || FocusManager.GetFocusedElement(root) is not Control focused) return null;
        for (DependencyObject? at = focused; at is not null; at = VisualTreeHelper.GetParent(at))
            if (at == holder) return focused.FocusState;
        return null;
    }

    /// The control that had focus is gone. Without this, focus would jump to the top of the window.
    private static void KeepFocus(ContentControl holder, FocusState state)
    {
        if (state == FocusState.Unfocused) return;
        // Only what is on screen can have the focus.
        if (holder.Content is FrameworkElement { IsLoaded: false } content)
        {
            void Go(object sender, RoutedEventArgs args)
            {
                content.Loaded -= Go;
                Move();
            }
            content.Loaded += Go;
        }
        else holder.DispatcherQueue.TryEnqueue(Move);

        void Move()
        {
            if (FocusIn(holder) is not null) return;
            var next = FocusManager.FindFirstFocusableElement(holder) as Control;
            // Nothing left to use in there: on to what Enter would press.
            for (DependencyObject? at = holder; next is null && at is not null; at = VisualTreeHelper.GetParent(at))
                next = PillButton.Inside(at).FirstOrDefault(button => button is { IsDefault: true, IsEnabled: true });
            if (next is null) Navigation.FocusSidebar(); else next.Focus(state);
        }
    }

    /// A line of text that changes.
    protected TextBlock Live(TextBlock text, Func<string> read)
    {
        Follow(read, value => text.Text = value);
        return text;
    }

    /// Work that goes on for as long as the view is on screen.
    protected void WhileShown(Func<CancellationToken, Task> work)
    {
        CancellationTokenSource? gone = null;
        async void Start(object sender, RoutedEventArgs args)
        {
            gone?.Cancel();
            gone = new CancellationTokenSource();
            try { await work(gone.Token); } catch (OperationCanceledException) { }
        }
        Loaded += Start;
        Unloaded += (_, _) => gone?.Cancel();
    }

    /// Lists don't compare by what is in them, so their keys are joined.
    protected static string Key<T>(IEnumerable<T> items, Func<T, object?> key) => string.Join('\n', items.Select(key));
}
