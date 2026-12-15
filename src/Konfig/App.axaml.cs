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
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;

namespace Konfig;

internal sealed partial class App : Application
{
    public override void Initialize()
        => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        ApplyAppIconToAllWindows();
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new MainWindow();
        }

        base.OnFrameworkInitializationCompleted();
    }

    // Every Konfig window (main and dialogs) shows the Khameleon icon in its title bar and taskbar entry.
    private void ApplyAppIconToAllWindows()
    {
        using Stream? iconStream = typeof(App).Assembly.GetManifestResourceStream("Khameleon.AppIcon.ico");
        if (iconStream is null)
        {
            return;
        }

        WindowIcon icon = new WindowIcon(iconStream);
        Style windowStyle = new Style(static selector => selector.Is<Window>());
        windowStyle.Setters.Add(new Setter(Window.IconProperty, icon));
        Styles.Add(windowStyle);
    }
}
