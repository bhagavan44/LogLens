using LogLens.Core.Layout;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace LogLens.App.Views;

/// <summary>
/// Lets a dialog's content shrink with the window. A <see cref="ContentDialog"/> does not: content with a fixed <c>Width</c> keeps it and runs
/// out of sight in a narrow window, and content with a fixed height pushes the buttons off a short one. A dialog states the size it would
/// like and gets the room that is left (<see cref="DialogSizing.Fit"/>), now and whenever the window is resized while the dialog is open.
/// </summary>
internal static class DialogFit
{
    /// <summary>
    /// What the dialog's frame takes around its content, in DIPs: the 24 px padding on each side plus some air at the window's edge, and the
    /// title, the button row, their padding and some air above and below.
    /// </summary>
    private const double FrameWidth = 80;
    private const double FrameHeight = 210;

    /// <summary>The narrowest and shortest the content shrinks to; below that the dialog scrolls instead.</summary>
    private const double WidthFloor = 280;
    private const double HeightFloor = 140;

    /// <summary>The room the content has: what the window leaves after the dialog's frame.</summary>
    public readonly record struct Room(double Width, double Height)
    {
        /// <summary>The width to give content that would like <paramref name="preferred"/>.</summary>
        public double FitWidth(double preferred) => DialogSizing.Fit(preferred, Width, WidthFloor);

        /// <summary>The height to give content that would like <paramref name="preferred"/>.</summary>
        public double FitHeight(double preferred) => DialogSizing.Fit(preferred, Height, HeightFloor);
    }

    /// <summary>
    /// Calls <paramref name="apply"/> with the room the window leaves, as the dialog loads and again each time the window changes
    /// size (or display scale) while it is open.
    /// </summary>
    public static void Attach(ContentDialog dialog, Action<Room> apply)
    {
        ArgumentNullException.ThrowIfNull(dialog);
        ArgumentNullException.ThrowIfNull(apply);

        XamlRoot? watched = null;
        void Run()
        {
            if (dialog.XamlRoot is { } root)
            {
                apply(new Room(root.Size.Width - FrameWidth, root.Size.Height - FrameHeight));
            }
        }

        void OnRootChanged(XamlRoot sender, XamlRootChangedEventArgs args) => Run();

        dialog.Loading += (_, _) => Run(); // before the first layout, so the dialog does not open at one size and jump to another
        dialog.Opened += (_, _) =>
        {
            Run();
            watched = dialog.XamlRoot;
            if (watched is not null)
            {
                watched.Changed += OnRootChanged;
            }
        };
        dialog.Closed += (_, _) =>
        {
            if (watched is not null)
            {
                watched.Changed -= OnRootChanged;
                watched = null;
            }
        };
    }
}
