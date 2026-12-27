using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace LogLens.Desktop.Views;

/// <summary>
/// A hint that points at a part of the window (UX-7), as WinUI's <c>TeachingTip</c>: it stays until it is answered, below its target wherever
/// that moves. It is part of the window rather than a popup, so a dialog covers it like the rest.
/// </summary>
public sealed partial class HintTip : UserControl
{
    private const double Gap = 2;
    private const double Edge = 8;

    private Control? _target;
    private bool _following;

    public HintTip() => InitializeComponent();

    /// <summary>The hint was closed (false), or the next one was asked for (true).</summary>
    public event EventHandler<bool>? Answered;

    /// <summary>Shows the hint below <paramref name="target"/>, or moves it there. The focus stays where it is.</summary>
    /// <param name="hasNext">Whether another hint follows.</param>
    public void Show(Control target, string title, string message, string closeText, bool hasNext)
    {
        _target = target;
        TitleText.Text = title;
        MessageText.Text = message;
        AutomationProperties.SetName(this, title);
        CloseButton.Content = closeText;
        NextButton.IsVisible = hasNext;
        (Buttons.Columns, Buttons.FirstColumn) = hasNext ? (2, 0) : (2, 1);
        IsVisible = true;
        if (!_following)
        {
            _following = true;
            LayoutUpdated += OnLayoutUpdated;
        }

        UpdateLayout();
        Place();
    }

    public void Hide()
    {
        LayoutUpdated -= OnLayoutUpdated;
        _following = false;
        _target = null;
        IsVisible = false;
    }

    /// <summary>Gives the focus to the first button.</summary>
    public void FocusButton() => (NextButton.IsVisible ? NextButton : CloseButton).Focus(NavigationMethod.Tab);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!e.Handled && e is { Key: Key.Escape, KeyModifiers: KeyModifiers.None })
        {
            e.Handled = true;
            Answered?.Invoke(this, false);
        }
    }

    private void OnLayoutUpdated(object? sender, EventArgs e) => Place();

    /// <summary>Centred below the target, within the window; the arrow points at the middle of the target.</summary>
    private void Place()
    {
        if (_target is null || this.GetVisualParent() is not Visual parent || _target.TranslatePoint(new Point(_target.Bounds.Width / 2, _target.Bounds.Height), parent) is not { } at)
        {
            return;
        }

        var width = DesiredSize.Width - Margin.Left - Margin.Right;
        var left = Math.Round(Math.Clamp(at.X - (width / 2), Edge, Math.Max(Edge, parent.Bounds.Width - width - Edge)));
        var arrow = Math.Clamp(Math.Round(at.X - left - (Arrow.Width / 2)), 12, Math.Max(12, width - Arrow.Width - 12));

        // Moved while drawing, not by its margin: that would be another layout, and this runs after each.
        if (RenderTransform is not TranslateTransform move)
        {
            RenderTransform = move = new TranslateTransform();
        }

        (move.X, move.Y) = (left, Math.Round(at.Y + Gap));
        if (Arrow.RenderTransform is not TranslateTransform point)
        {
            Arrow.RenderTransform = point = new TranslateTransform();
        }

        point.X = arrow;
    }

    private void OnNextClick(object? sender, RoutedEventArgs e) => Answered?.Invoke(this, true);

    private void OnCloseClick(object? sender, RoutedEventArgs e) => Answered?.Invoke(this, false);
}
