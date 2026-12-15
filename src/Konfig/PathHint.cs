/* -------------------------------------------------------------------------
*    __  __  _                                   _
*   | | / / | |__     ___    ________      __   | |    __     __     _____
*   |  / /  |  _  \  /   \  /  _   _ \   /`__'\ | |  /`__'\  /   \  |  _  |
*   |  \ \  | | | | |  O  | | | | | | | |  ___/ | | |  ___/ |  O  | | | | |
*   |_| \_\ |_| |_|  \_/|_| |_| |_| |_|  \___\  |_|  \___\   \___/  |_| |_|
*
*
*   Khameleon (c) 2006-2026  - Universal Arcade Cabinet Front End
*
*   Written by Cakemeister: cakemeister1467@gmail.com
*
*   Licensed under the GNU General Public License, version 3 or
*   (at your option) any later version.
*
*   See README.md and LICENSE for more information
*
* --------------------------------------------------------------------------
*/
using Avalonia.Controls;
using Avalonia.Media;
using Khameleon.LibCore.IO;

namespace Konfig;

// A note under a path field saying why the path cannot be used on this computer: red when it cannot work here
// at all ({emulators} unset, a Windows drive path on Linux or macOS), amber when nothing is there yet.
internal static class PathHint
{
    public static readonly IBrush ErrorBrush = Brushes.Firebrick;
    public static readonly IBrush WarningBrush = new SolidColorBrush(Color.FromRgb(166, 110, 0));
    public static readonly IBrush InfoBrush = Brushes.DimGray;

    public static TextBlock Create()
    {
        return new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            FontSize = 12,
            IsVisible = false
        };
    }

    // Keeps the note in step with the field as it is edited.
    public static TextBlock Attach(TextBox input, string appRoot, ConfiguredPathTarget target)
    {
        TextBlock hint = Create();
        void Update()
        {
            Show(hint, input.Text, appRoot, target);
        }

        input.TextChanged += (_, _) => Update();
        Update();
        return hint;
    }

    public static void Show(TextBlock hint, string? value, string appRoot, ConfiguredPathTarget target)
    {
        ConfiguredPathProblem problem = ConfiguredPath.CheckPath(value, appRoot, target, out string message);
        SetText(hint, message, problem == ConfiguredPathProblem.NotFound ? WarningBrush : ErrorBrush);
    }

    public static void SetText(TextBlock hint, string message, IBrush brush)
    {
        hint.Text = message;
        hint.Foreground = brush;
        hint.IsVisible = message.Length > 0;
    }
}
