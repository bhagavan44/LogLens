using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;

namespace LogLens.Desktop.Views;

/// <summary>
/// A text box for a password or a passphrase. It shows dots, keeps no copies to undo to, can't be copied from, and assistive technology is told
/// neither the text nor its length: the peer of an ordinary <see cref="TextBox"/> hands the text to every program that asks.
/// </summary>
public sealed class PasswordBox : TextBox
{
    public PasswordBox()
    {
        PasswordChar = '●';
        IsUndoEnabled = false;
    }

    protected override Type StyleKeyOverride => typeof(TextBox);

    /// <summary>Returns what was typed and removes it from the control.</summary>
    public string Take()
    {
        var text = Text ?? string.Empty;
        Text = null;
        return text;
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    private sealed class Peer(PasswordBox owner) : ControlAutomationPeer(owner), IValueProvider
    {
        public bool IsReadOnly => owner.IsReadOnly;

        public string? Value => string.Empty;

        public void SetValue(string? value) => owner.Text = value;

        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Edit;
    }
}
