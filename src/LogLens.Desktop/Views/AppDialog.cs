using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using LogLens.Core.Diagnostics;

namespace LogLens.Desktop.Views;

/// <summary>How a dialog was closed.</summary>
public enum DialogResult
{
    /// <summary>With Cancel or Close, with Esc, or because the window closed.</summary>
    None,

    Primary,
    Secondary,
}

/// <summary>
/// A dialog in the window, shown with <see cref="DialogHost.ShowAsync"/>: a title, any content, and up to three buttons. Enter is the first
/// button and Esc the last. It is as wide as <see cref="PreferredWidth"/> or as the window allows, and content that is too high scrolls.
/// For a few lines of text create one with that text as its content; a dialog with fields is a XAML class derived from this one.
/// </summary>
[TemplatePart("PART_Buttons", typeof(UniformGrid))]
[TemplatePart("PART_Primary", typeof(Button))]
[TemplatePart("PART_Secondary", typeof(Button))]
[TemplatePart("PART_Close", typeof(Button))]
public class AppDialog : ContentControl
{
    public static readonly StyledProperty<string> TitleProperty = AvaloniaProperty.Register<AppDialog, string>(nameof(Title), string.Empty);

    /// <summary>The button that does what the dialog is for; null for a dialog that only informs.</summary>
    public static readonly StyledProperty<string?> PrimaryTextProperty = AvaloniaProperty.Register<AppDialog, string?>(nameof(PrimaryText));

    public static readonly StyledProperty<string?> SecondaryTextProperty = AvaloniaProperty.Register<AppDialog, string?>(nameof(SecondaryText));

    public static readonly StyledProperty<string> CloseTextProperty = AvaloniaProperty.Register<AppDialog, string>(nameof(CloseText), "Cancel");

    public static readonly StyledProperty<bool> IsPrimaryEnabledProperty = AvaloniaProperty.Register<AppDialog, bool>(nameof(IsPrimaryEnabled), true);

    public static readonly StyledProperty<bool> IsSecondaryEnabledProperty = AvaloniaProperty.Register<AppDialog, bool>(nameof(IsSecondaryEnabled), true);

    public static readonly StyledProperty<double> PreferredWidthProperty = AvaloniaProperty.Register<AppDialog, double>(nameof(PreferredWidth), 480);

    /// <summary>Why the dialog can't go on, shown above the buttons; null for nothing.</summary>
    public static readonly StyledProperty<string?> ErrorProperty = AvaloniaProperty.Register<AppDialog, string?>(nameof(Error));

    /// <summary>What the title, the buttons and the space around them take from the height of the window, in DIPs.</summary>
    private const double FrameHeight = 180;

    private Button? _primary;
    private Button? _secondary;
    private Button? _close;
    private UniformGrid? _buttons;
    private bool _working;

    static AppDialog()
    {
        // Focusable, so that a click between the fields leaves the focus in the dialog. Tab goes round inside it.
        FocusableProperty.OverrideDefaultValue<AppDialog>(true);
        IsTabStopProperty.OverrideDefaultValue<AppDialog>(false);
        KeyboardNavigation.TabNavigationProperty.OverrideDefaultValue<AppDialog>(KeyboardNavigationMode.Cycle);
        AutomationProperties.ControlTypeOverrideProperty.OverrideDefaultValue<AppDialog>(AutomationControlType.Window);
    }

    /// <summary>The dialog wants to close with this result.</summary>
    internal event EventHandler<DialogResult>? CloseRequested;

    /// <summary>An action of the dialog failed unexpectedly. The user sees it in the dialog; the app writes it to its diagnostics log (NFR-12).</summary>
    internal event EventHandler<Exception>? Failed;

    public string Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string? PrimaryText
    {
        get => GetValue(PrimaryTextProperty);
        set => SetValue(PrimaryTextProperty, value);
    }

    public string? SecondaryText
    {
        get => GetValue(SecondaryTextProperty);
        set => SetValue(SecondaryTextProperty, value);
    }

    public string CloseText
    {
        get => GetValue(CloseTextProperty);
        set => SetValue(CloseTextProperty, value);
    }

    public bool IsPrimaryEnabled
    {
        get => GetValue(IsPrimaryEnabledProperty);
        set => SetValue(IsPrimaryEnabledProperty, value);
    }

    public bool IsSecondaryEnabled
    {
        get => GetValue(IsSecondaryEnabledProperty);
        set => SetValue(IsSecondaryEnabledProperty, value);
    }

    public double PreferredWidth
    {
        get => GetValue(PreferredWidthProperty);
        set => SetValue(PreferredWidthProperty, value);
    }

    public string? Error
    {
        get => GetValue(ErrorProperty);
        set => SetValue(ErrorProperty, value);
    }

    protected override Type StyleKeyOverride => typeof(AppDialog);

    /// <summary>What has the focus when the dialog opens; null for its first control.</summary>
    protected internal virtual Control? InitialFocus => null;

    /// <summary>
    /// The first or second button was chosen: checks the input and does the work. False keeps the dialog open, with <see cref="Error"/> or a
    /// message of its own saying why. The buttons are off meanwhile, but the dialog can still be cancelled.
    /// </summary>
    protected virtual Task<bool> OnAcceptAsync(DialogResult result) => Task.FromResult(true);

    /// <summary>
    /// The window has room for content of this height, now and whenever its size changes. A dialog with a list gives the list less of it, so
    /// that only the list scrolls (<see cref="Core.Layout.DialogSizing"/>); one that does nothing scrolls as a whole.
    /// </summary>
    protected virtual void FitHeight(double available)
    {
    }

    /// <summary>The dialog closed, however that came about: stop what it still does.</summary>
    protected internal virtual void OnClosed()
    {
    }

    /// <summary>Closes the dialog.</summary>
    protected void Close(DialogResult result) => CloseRequested?.Invoke(this, result);

    internal void Fit(Size window) => FitHeight(window.Height - FrameHeight);

    /// <summary>Enter and Esc, wherever the focus is in the dialog, unless a control of the dialog used them.</summary>
    internal void HandleKey(KeyEventArgs e)
    {
        if (e.KeyModifiers != KeyModifiers.None)
        {
            return;
        }

        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Close(DialogResult.None);
        }
        else if (e.Key == Key.Enter)
        {
            e.Handled = true;
            if (PrimaryText is null)
            {
                Close(DialogResult.None);
            }
            else if (IsPrimaryEnabled)
            {
                Accept(DialogResult.Primary);
            }
        }
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        _buttons = e.NameScope.Get<UniformGrid>("PART_Buttons");
        _primary = e.NameScope.Get<Button>("PART_Primary");
        _secondary = e.NameScope.Get<Button>("PART_Secondary");
        _close = e.NameScope.Get<Button>("PART_Close");
        _primary.Click += (_, _) => Accept(DialogResult.Primary);
        _secondary.Click += (_, _) => Accept(DialogResult.Secondary);
        _close.Click += (_, _) => Close(DialogResult.None);
        SyncButtons();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == TitleProperty)
        {
            AutomationProperties.SetName(this, Title);
        }
        else if (change.Property == PrimaryTextProperty || change.Property == SecondaryTextProperty
            || change.Property == IsPrimaryEnabledProperty || change.Property == IsSecondaryEnabledProperty)
        {
            SyncButtons();
        }
    }

    private void SyncButtons()
    {
        if (_buttons is null)
        {
            return;
        }

        _primary!.IsVisible = PrimaryText is not null;
        _secondary!.IsVisible = SecondaryText is not null;
        _primary.IsEnabled = IsPrimaryEnabled && !_working;
        _secondary.IsEnabled = IsSecondaryEnabled && !_working;

        // The buttons share the width; one alone takes the right half.
        var count = 1 + (_primary.IsVisible ? 1 : 0) + (_secondary.IsVisible ? 1 : 0);
        (_buttons.Columns, _buttons.FirstColumn) = count == 1 ? (2, 1) : (count, 0);
        _close!.Classes.Set("accent", PrimaryText is null);
    }

    private async void Accept(DialogResult result)
    {
        if (_working)
        {
            return;
        }

        Error = null;
        _working = true;
        SyncButtons();
        var accepted = false;
        try
        {
            accepted = await OnAcceptAsync(result);
        }
        catch (Exception ex) when (!CrashPolicy.IsCorrupting(ex))
        {
            Error = $"Something went wrong: {ex.Message}";
            Failed?.Invoke(this, ex);
        }
        finally
        {
            _working = false;
            SyncButtons();
        }

        if (accepted)
        {
            Close(result);
        }
    }
}
