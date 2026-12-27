using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Interactivity;
using LogLens.ViewModels;

namespace LogLens.Desktop.Views;

/// <summary>A non-blocking message above the content (UX-3, UX-7), as WinUI's <c>InfoBar</c>; hidden while there is nothing to say.</summary>
public sealed partial class NoticeBar : UserControl
{
    public static readonly StyledProperty<Notice?> NoticeProperty =
        AvaloniaProperty.Register<NoticeBar, Notice?>(nameof(Notice), defaultBindingMode: BindingMode.TwoWay);

    public NoticeBar() => InitializeComponent();

    /// <summary>The user closed the notice.</summary>
    public event EventHandler? Closed;

    public Notice? Notice
    {
        get => GetValue(NoticeProperty);
        set => SetValue(NoticeProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != NoticeProperty)
        {
            return;
        }

        IsVisible = Notice is not null;
        if (Notice is { } notice)
        {
            Bar.Classes.Set("warning", notice.Severity == NoticeSeverity.Warning);
            Bar.Classes.Set("error", notice.Severity == NoticeSeverity.Error);
            TitleText.Text = notice.Title;
            MessageText.Text = notice.Message;
            var severity = notice.Severity == NoticeSeverity.Informational ? "Information" : notice.Severity.ToString();
            AutomationProperties.SetName(Message, $"{severity}: {notice.Title}. {notice.Message}");
        }
    }

    private void OnCloseClick(object? sender, RoutedEventArgs e)
    {
        SetCurrentValue(NoticeProperty, null);
        Closed?.Invoke(this, EventArgs.Empty);
    }
}
