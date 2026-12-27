using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace LogLens.Desktop.Views;

/// <summary>
/// Shows dialogs over the window's content. They are part of the window rather than windows of their own: they can't get lost behind it, need
/// nothing from the window manager, and shrink with it. While one is open everything below is disabled, which keeps out the focus, the menu and
/// the shortcuts. A dialog that is opened from another one, or by something that happens meanwhile, goes on top; the one below waits.
/// </summary>
public sealed class DialogHost : Panel
{
    /// <summary>What the dialogs cover.</summary>
    public static readonly StyledProperty<Control?> CoveredProperty = AvaloniaProperty.Register<DialogHost, Control?>(nameof(Covered));

    private readonly List<Layer> _open = [];
    private TopLevel? _window;

    public DialogHost() => IsVisible = false;

    /// <summary>The last dialog closed and what had the focus before is gone: the window decides what gets it.</summary>
    public event EventHandler? FocusLost;

    /// <summary>An action of a dialog failed unexpectedly; the dialog already says so.</summary>
    public event EventHandler<Exception>? DialogFailed;

    public Control? Covered
    {
        get => GetValue(CoveredProperty);
        set => SetValue(CoveredProperty, value);
    }

    /// <summary>The dialog the user is in; null when none is open.</summary>
    public AppDialog? Current => _open.Count == 0 ? null : _open[^1].Dialog;

    /// <summary>
    /// Shows <paramref name="dialog"/> and completes when it is closed. The focus is then back where it was.
    /// </summary>
    public Task<DialogResult> ShowAsync(AppDialog dialog)
    {
        ArgumentNullException.ThrowIfNull(dialog);
        if (_open.Any(layer => ReferenceEquals(layer.Dialog, dialog)))
        {
            throw new InvalidOperationException("The dialog is already open.");
        }

        var layer = new Layer(dialog, new Panel { Children = { new Border { Classes = { "smoke" } }, dialog } }, FocusedControl());
        SetBelowEnabled(false);
        _open.Add(layer);
        dialog.CloseRequested += OnCloseRequested;
        dialog.Failed += OnFailed;
        try
        {
            dialog.Fit(Bounds.Size == default && _window is not null ? _window.ClientSize : Bounds.Size);
            Children.Add(layer.Visual);
            IsVisible = true;
            UpdateLayout(); // the content is there to take the focus only when its template is
            FocusInside(dialog);
        }
        catch (Exception)
        {
            Close(layer, DialogResult.None); // never a window that stays disabled behind a dialog that failed to show
            throw;
        }

        return layer.Closed.Task;
    }

    /// <summary>Closes every open dialog as if it had been cancelled.</summary>
    public void CloseAll()
    {
        while (_open.Count > 0)
        {
            Close(_open[^1], DialogResult.None);
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _window = TopLevel.GetTopLevel(this);
        _window?.AddHandler(KeyDownEvent, OnWindowKeyDown);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _window?.RemoveHandler(KeyDownEvent, OnWindowKeyDown);
        _window = null;
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        foreach (var layer in _open)
        {
            layer.Dialog.Fit(e.NewSize);
        }
    }

    // On the window, so that the keys work also when a click beside the dialog took the focus away.
    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        if (!e.Handled)
        {
            Current?.HandleKey(e);
        }
    }

    private void OnCloseRequested(object? sender, DialogResult result)
    {
        if (_open.Find(layer => ReferenceEquals(layer.Dialog, sender)) is { } layer)
        {
            Close(layer, result);
        }
    }

    private void OnFailed(object? sender, Exception e) => DialogFailed?.Invoke(this, e);

    private void Close(Layer layer, DialogResult result)
    {
        // A dialog can close while another is on top of it: that one belongs to it, or was waiting for an answer that no longer matters.
        while (_open.Count > 0 && !ReferenceEquals(_open[^1], layer))
        {
            Close(_open[^1], DialogResult.None);
        }

        _open.Remove(layer);
        layer.Dialog.CloseRequested -= OnCloseRequested;
        layer.Dialog.Failed -= OnFailed;
        Children.Remove(layer.Visual);
        layer.Visual.Children.Clear();
        IsVisible = _open.Count > 0;
        SetBelowEnabled(true);
        layer.Dialog.OnClosed();

        if (layer.FocusedBefore is not { IsEffectivelyVisible: true, IsEffectivelyEnabled: true } before || TopLevel.GetTopLevel(before) is null || !before.Focus())
        {
            if (Current is { } below)
            {
                FocusInside(below);
            }
            else
            {
                FocusLost?.Invoke(this, EventArgs.Empty);
            }
        }

        layer.Closed.TrySetResult(result);
    }

    private void SetBelowEnabled(bool enabled)
    {
        if ((Current ?? Covered) is { } below)
        {
            below.IsEnabled = enabled;
        }
    }

    // A menu that is closing has the focus for the last time: it is no place to come back to.
    private Control? FocusedControl()
        => _window?.FocusManager?.GetFocusedElement() is Control control && control.FindAncestorOfType<MenuItem>(includeSelf: true) is null ? control : null;

    private static void FocusInside(AppDialog dialog)
    {
        var target = dialog.InitialFocus
            ?? dialog.GetVisualDescendants().OfType<Control>().FirstOrDefault(c => c is { Focusable: true, IsTabStop: true, IsEffectivelyEnabled: true, IsEffectivelyVisible: true });
        if (target?.Focus(NavigationMethod.Tab) != true)
        {
            dialog.Focus();
        }
    }

    private sealed record Layer(AppDialog Dialog, Panel Visual, Control? FocusedBefore)
    {
        public TaskCompletionSource<DialogResult> Closed { get; } = new();
    }
}
