using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using LogLens.Core.Layout;
using LogLens.Desktop.Services;

namespace LogLens.Desktop.Views;

/// <summary>Help ▸ Keyboard shortcuts (F1): what <see cref="Shortcuts.List"/> holds.</summary>
public sealed partial class ShortcutsDialog : AppDialog
{
    public ShortcutsDialog()
    {
        InitializeComponent();
        Rows.ItemsSource = Shortcuts.Current.List;

        // Enter closes the dialog; the list would take it to select a row.
        Rows.AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                HandleKey(e);
            }
        }, RoutingStrategies.Tunnel);
    }

    protected internal override Control? InitialFocus => Rows.ContainerFromIndex(0);

    protected override void FitHeight(double available) => Rows.Height = DialogSizing.Fit(520, available, 120);
}
