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
using Avalonia.Media;

namespace Konfig;

internal sealed class SkinElementSourceWindow : Window
{
    private readonly TextBox _source = new()
    {
        AcceptsReturn = true,
        AcceptsTab = true,
        FontFamily = FontFamily.Parse("Consolas, Menlo, monospace"),
        FontSize = 13,
        TextWrapping = TextWrapping.NoWrap
    };
    private readonly TextBlock _status = new();
    private readonly Func<string, string?> _save;
    private bool _dirty;
    private bool _allowClose;
    private bool _closePromptOpen;

    public SkinElementSourceWindow(string title, string heading, string source, Func<string, string?> save)
    {
        _save = save;
        Title = title;
        Width = 920;
        Height = 720;
        MinWidth = 640;
        MinHeight = 420;
        Background = Brushes.WhiteSmoke;
        BuildUi(heading, source);
    }

    private void BuildUi(string heading, string source)
    {
        DockPanel shell = new()
        {
            Margin = new Thickness(14)
        };
        Content = shell;

        StackPanel header = new()
        {
            Orientation = Avalonia.Layout.Orientation.Horizontal,
            Spacing = 8,
            Margin = new Thickness(0, 0, 0, 10)
        };
        header.Children.Add(new TextBlock
        {
            Text = heading,
            FontSize = 20,
            FontWeight = FontWeight.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(29, 46, 64)),
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
        });
        header.Children.Add(Button("Apply", Apply));
        header.Children.Add(Button("Close", RequestClose));
        DockPanel.SetDock(header, Dock.Top);
        shell.Children.Add(header);

        _status.Foreground = Brushes.DimGray;
        _status.TextWrapping = TextWrapping.Wrap;
        _status.Margin = new Thickness(0, 8, 0, 0);
        DockPanel.SetDock(_status, Dock.Bottom);
        shell.Children.Add(_status);

        _source.Text = source;
        _source.TextChanged += (_, _) => _dirty = true;
        shell.Children.Add(new Border
        {
            BorderBrush = new SolidColorBrush(Color.FromRgb(190, 203, 216)),
            BorderThickness = new Thickness(1),
            Background = Brushes.White,
            Child = _source
        });
    }

    private void Apply()
        => TryApply();

    private bool TryApply()
    {
        string? error = _save(_source.Text ?? string.Empty);
        if (string.IsNullOrWhiteSpace(error))
        {
            _status.Foreground = new SolidColorBrush(Color.FromRgb(45, 107, 65));
            _status.Text = "Source applied.";
            _dirty = false;
            return true;
        }

        _status.Foreground = Brushes.Firebrick;
        _status.Text = error;
        return false;
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        if (!_allowClose && _dirty)
        {
            e.Cancel = true;
            ShowUnsavedChangesPrompt();
        }

        base.OnClosing(e);
    }

    private void RequestClose()
        => Close();

    private void ApplyAndClose()
    {
        if (TryApply())
        {
            CloseAfterPrompt();
        }
    }

    private void CloseAfterPrompt()
    {
        _allowClose = true;
        Close();
    }

    private void ShowUnsavedChangesPrompt()
    {
        if (_closePromptOpen)
        {
            return;
        }

        _closePromptOpen = true;
        UnsavedChangesWindow prompt = new(
            Title ?? "source",
            ApplyAndClose,
            CloseAfterPrompt);
        prompt.Closed += (_, _) => _closePromptOpen = false;
        prompt.Show(this);
    }

    private static Button Button(string text, Action action)
    {
        Button button = new()
        {
            Content = text,
            Padding = new Thickness(12, 6),
            MinWidth = 86
        };
        button.Click += (_, _) => action();
        return button;
    }
}
