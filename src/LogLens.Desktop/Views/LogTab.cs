using System.ComponentModel;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using LogLens.ViewModels;

namespace LogLens.Desktop.Views;

/// <summary>
/// The tab of one open log (FR-O2): its name, whether it is a merged view, and whether it is live. The mark of a live tail is a dot, and of
/// one that is held back two bars, so it does not depend on the colour (UX-5).
/// </summary>
[TemplatePart("PART_Close", typeof(Button))]
[PseudoClasses(":merged", ":live", ":attention")]
public sealed class LogTab : TabStripItem
{
    private Button? _closeButton;

    public LogTab(LogViewModel log)
    {
        Log = log;
        AutomationProperties.SetControlTypeOverride(this, AutomationControlType.TabItem);
        Update();
    }

    /// <summary>The close button or a middle click.</summary>
    public event EventHandler? CloseRequested;

    public LogViewModel Log { get; }

    /// <summary>Takes over what the tab shows of its log: a rolling log moved to its next file, or the tail started, paused or stopped.</summary>
    public void Update()
    {
        Content = MainViewModel.TabTitle(Log);
        PseudoClasses.Set(":merged", Log.IsMerged);
        PseudoClasses.Set(":live", Log.TailTone == TailTone.Live);
        PseudoClasses.Set(":attention", Log.TailTone == TailTone.Attention);

        var state = Log.IsFollowing ? Log.TailStatus : string.Empty;
        ToolTip.SetTip(this, state.Length == 0 ? MainViewModel.TabToolTip(Log) : $"{MainViewModel.TabToolTip(Log)}\n{state}");
        AutomationProperties.SetName(this, MainViewModel.TabName(Log));
        AutomationProperties.SetHelpText(this, state);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Log.PropertyChanged += OnLogPropertyChanged;
        Update();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        Log.PropertyChanged -= OnLogPropertyChanged;
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        if (_closeButton is not null)
        {
            _closeButton.Click -= OnCloseClick;
        }

        _closeButton = e.NameScope.Get<Button>("PART_Close");
        _closeButton.Click += OnCloseClick;
    }

    // The middle button closes the tab it was pressed and released on, as in a browser; it never selects it.
    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        if (e.InitialPressMouseButton == MouseButton.Middle)
        {
            e.Handled = true;
            if (new Rect(Bounds.Size).Contains(e.GetPosition(this)))
            {
                CloseRequested?.Invoke(this, EventArgs.Empty);
            }

            return;
        }

        base.OnPointerReleased(e);
    }

    private void OnCloseClick(object? sender, EventArgs e) => CloseRequested?.Invoke(this, EventArgs.Empty);

    private void OnLogPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(LogViewModel.TailTone) or nameof(LogViewModel.IsMerged))
        {
            Update();
        }
    }
}
