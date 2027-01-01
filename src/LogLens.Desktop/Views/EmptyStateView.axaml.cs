using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using LogLens.Desktop.Services;

namespace LogLens.Desktop.Views;

/// <summary>Shown when no file is open (UX-2): the drop zone, the Open buttons and the recent files.</summary>
public sealed partial class EmptyStateView : UserControl
{
    public EmptyStateView()
    {
        InitializeComponent();
        Hint.Text = $"or open them with the buttons below ({Shortcuts.Current.Text(Shortcuts.Current.Open)}, {Shortcuts.Current.Text(Shortcuts.Current.OpenFolder)}, {Shortcuts.Current.Text(Shortcuts.Current.OpenRemote)} for a remote host). Each file opens in a tab, or merge several into one view. LogLens reads logs written by Serilog, NLog, log4net and the .NET console logger, and never changes them.";
    }

    public event EventHandler? OpenRequested;

    public event EventHandler? OpenFolderRequested;

    /// <summary>Remote host was clicked (FR-O7).</summary>
    public event EventHandler? OpenRemoteRequested;

    /// <summary>A recent file was clicked; carries its path.</summary>
    public event EventHandler<string>? RecentFileRequested;

    /// <summary>Shows <paramref name="files"/> (newest first) as links; the list is hidden when it is empty.</summary>
    public void SetRecentFiles(IReadOnlyList<string> files)
    {
        RecentList.Children.Clear();
        foreach (var path in files)
        {
            var link = new HyperlinkButton
            {
                Content = new TextBlock { Text = Path.GetFileName(path), TextTrimming = TextTrimming.CharacterEllipsis },
                Padding = new Thickness(4, 2),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left,
            };
            ToolTip.SetTip(link, path);
            AutomationProperties.SetName(link, $"Open {Path.GetFileName(path)}");
            AutomationProperties.SetHelpText(link, path);
            link.Click += (_, _) => RecentFileRequested?.Invoke(this, path);
            RecentList.Children.Add(link);
        }

        RecentPanel.IsVisible = files.Count > 0;
    }

    public void FocusOpen() => OpenButton.Focus();

    private void OnOpenClick(object? sender, RoutedEventArgs e) => OpenRequested?.Invoke(this, EventArgs.Empty);

    private void OnOpenFolderClick(object? sender, RoutedEventArgs e) => OpenFolderRequested?.Invoke(this, EventArgs.Empty);

    private void OnOpenRemoteClick(object? sender, RoutedEventArgs e) => OpenRemoteRequested?.Invoke(this, EventArgs.Empty);
}
