using Avalonia.Automation;
using Avalonia.Controls;

namespace LogLens.Desktop.Views;

/// <summary>One question while connecting to an SSH host (<see cref="SshPrompts"/>): a password or passphrase, or whether to trust a host key.</summary>
public sealed partial class SshPromptDialog : AppDialog
{
    /// <param name="title">The question.</param>
    /// <param name="message">What it is about.</param>
    /// <param name="primary">The button that answers it.</param>
    /// <param name="secretName">What is typed; null for a question without a text.</param>
    /// <param name="fingerprint">The host key to compare; null for none.</param>
    public SshPromptDialog(string title, string message, string primary, string? secretName = null, string? fingerprint = null)
    {
        InitializeComponent();
        Title = title;
        PrimaryText = primary;
        MessageText.Text = message;
        FingerprintText.Text = fingerprint;
        FingerprintText.IsVisible = fingerprint is not null;
        SecretBox.IsVisible = secretName is not null;
        AutomationProperties.SetName(SecretBox, secretName);
        AutomationProperties.SetHelpText(this, fingerprint is null ? message : $"{message}\n{fingerprint}"); // a screen reader says it with the title
    }

    /// <summary>What was typed, once the first button was chosen; the control no longer has it then.</summary>
    public string Answer { get; private set; } = string.Empty;

    protected internal override Control? InitialFocus => SecretBox.IsVisible ? SecretBox : null;

    /// <summary>Closes the dialog as if it had been cancelled: the answer no longer matters.</summary>
    public void Dismiss() => Close(DialogResult.None);

    protected override Task<bool> OnAcceptAsync(DialogResult result)
    {
        Answer = SecretBox.Take();
        return Task.FromResult(true);
    }

    protected internal override void OnClosed() => SecretBox.Take();
}
