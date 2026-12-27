using Avalonia.Automation;
using Avalonia.Controls;

namespace LogLens.Desktop.Views;

/// <summary>
/// Tells a screen reader something that happened away from the focus: an invisible live region, whose text is read out when it changes.
/// </summary>
public sealed class Announcer : TextBlock
{
    public Announcer()
    {
        AutomationProperties.SetLiveSetting(this, AutomationLiveSetting.Polite);
        Opacity = 0;
        IsHitTestVisible = false;
        Width = Height = 1;
        ClipToBounds = true;
    }

    protected override Type StyleKeyOverride => typeof(TextBlock);

    public void Say(string text)
    {
        Text = string.Empty; // so that the same text is read out again
        Text = text;
    }
}
