namespace LogLens.Desktop.Views;

/// <summary>Asks for an event number or a time (FR-G7). The input is resolved by the view-model; the dialog stays open on an error.</summary>
public sealed partial class GoToDialog : AppDialog
{
    private readonly Func<string, (int Row, string? Error)> _resolve;

    public GoToDialog(Func<string, (int Row, string? Error)> resolve)
    {
        _resolve = resolve ?? throw new ArgumentNullException(nameof(resolve));
        InitializeComponent();
    }

    /// <summary>The row to reveal once the dialog closed with Go; -1 otherwise.</summary>
    public int TargetRow { get; private set; } = -1;

    protected override Task<bool> OnAcceptAsync(DialogResult result)
    {
        (TargetRow, Error) = _resolve(InputBox.Text ?? string.Empty);
        return Task.FromResult(Error is null);
    }
}
