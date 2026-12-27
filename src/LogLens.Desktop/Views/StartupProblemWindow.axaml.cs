using Avalonia.Controls;
using Avalonia.Interactivity;

namespace LogLens.Desktop.Views;

/// <summary>Shown instead of the main window when the command line can't be used, since a launcher or a file manager shows no terminal.</summary>
public sealed partial class StartupProblemWindow : Window
{
    /// <summary>For the XAML loader.</summary>
    public StartupProblemWindow()
        : this(string.Empty)
    {
    }

    public StartupProblemWindow(string problem)
    {
        InitializeComponent();
        ProblemText.Text = problem;
        Opened += (_, _) => CloseButton.Focus();
    }

    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();
}
