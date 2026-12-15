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

using System.Globalization;
using System.Text;
using System.Xml.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Khameleon.LibCore.Animation;
using Khameleon.LibCore.IO;

namespace Konfig;

internal sealed class AnimationClipEditorWindow : Window
{
    private readonly string _filePath;
    private readonly XDocument _document;
    private readonly Action _saved;
    private readonly TextBox _delay = new();
    private readonly CheckBox _loop = new() { Content = "Loop" };
    private readonly ComboBox _aspectConstraint = new()
    {
        ItemsSource = new[] { "None", "Horizontal", "Vertical", "Both" },
        MinWidth = 160
    };
    private readonly StackPanel _stepRows = new() { Spacing = 8 };
    private readonly TextBlock _status = new();
    private XElement _animationElement;
    private bool _dirty;
    private bool _allowClose;
    private bool _closePromptOpen;
    private bool _refreshing;

    private AnimationClipEditorWindow(string filePath, XDocument document, XElement animationElement, Action saved)
    {
        _filePath = filePath;
        _document = document;
        _animationElement = animationElement;
        _saved = saved;
        Title = "Animation Clip Editor";
        Width = 980;
        Height = 760;
        MinWidth = 720;
        MinHeight = 520;
        Background = Brushes.WhiteSmoke;
        BuildUi();
        RefreshUi();
    }

    public static bool TryCreate(
        string animationDirectory,
        string animationName,
        Action saved,
        out AnimationClipEditorWindow? window,
        out string error)
    {
        window = null;
        error = string.Empty;
        string normalizedName = (animationName ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(normalizedName))
        {
            error = "Select or enter an animation clip name first.";
            return false;
        }

        if (!Directory.Exists(animationDirectory))
        {
            error = $"Animation directory not found: {animationDirectory}";
            return false;
        }

        foreach (string path in Directory.EnumerateFiles(animationDirectory, "*.kan", CaseInsensitivePath.PatternOptions()))
        {
            XDocument document;
            try
            {
                document = XDocument.Load(path, LoadOptions.PreserveWhitespace);
            }
            catch
            {
                continue;
            }

            XElement? animation = document.Root?
                .Element("Animations")?
                .Elements("Animation")
                .FirstOrDefault(element => string.Equals(ReadChild(element, "Name"), normalizedName, StringComparison.OrdinalIgnoreCase));
            if (animation is not null)
            {
                window = new AnimationClipEditorWindow(path, document, animation, saved);
                return true;
            }
        }

        error = $"Animation clip '{normalizedName}' was not found in {animationDirectory}.";
        return false;
    }

    private void BuildUi()
    {
        DockPanel shell = new()
        {
            Margin = new Thickness(14)
        };
        Content = shell;

        WrapPanel header = new()
        {
            ItemSpacing = 8,
            LineSpacing = 8,
            Margin = new Thickness(0, 0, 0, 10)
        };
        header.Children.Add(new TextBlock
        {
            Text = "Animation Clip",
            FontSize = 21,
            FontWeight = FontWeight.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(29, 46, 64)),
            VerticalAlignment = VerticalAlignment.Center
        });
        header.Children.Add(Button("Edit XML...", EditClipSource));
        header.Children.Add(Button("Add Step", AddStep));
        header.Children.Add(Button("Save", () => Save()));
        header.Children.Add(Button("Close", Close));
        DockPanel.SetDock(header, Dock.Top);
        shell.Children.Add(header);

        _status.Foreground = Brushes.DimGray;
        _status.TextWrapping = TextWrapping.Wrap;
        _status.Margin = new Thickness(0, 8, 0, 0);
        DockPanel.SetDock(_status, Dock.Bottom);
        shell.Children.Add(_status);

        StackPanel body = new()
        {
            Spacing = 10
        };
        body.Children.Add(Field("File", new TextBox { Text = _filePath, IsReadOnly = true }));
        body.Children.Add(Field("Name", new TextBox { Text = ClipName(), IsReadOnly = true }));
        _delay.TextChanged += (_, _) => MarkDirty();
        body.Children.Add(Field("Delay Seconds", _delay));
        _loop.PropertyChanged += (_, args) =>
        {
            if (args.Property == CheckBox.IsCheckedProperty)
            {
                MarkDirty();
            }
        };
        body.Children.Add(_loop);
        _aspectConstraint.SelectionChanged += (_, _) => MarkDirty();
        body.Children.Add(Field("Aspect Ratio Constraint (None stretches offsets and sizes with the screen; the others keep circles round)", _aspectConstraint));
        body.Children.Add(new TextBlock
        {
            Text = "Steps",
            FontSize = 17,
            FontWeight = FontWeight.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(29, 46, 64))
        });
        body.Children.Add(_stepRows);
        shell.Children.Add(new ScrollViewer { Content = body });
    }

    private void RefreshUi()
    {
        _refreshing = true;
        try
        {
            _delay.Text = ReadChild(_animationElement, "Delay", "0");
            _loop.IsChecked = ReadBoolChild(_animationElement, "Loop");
            _aspectConstraint.SelectedItem = NormalizeAspectConstraint(ReadChild(_animationElement, "AspectRatioConstraint", "None"));
            _stepRows.Children.Clear();
            List<XElement> steps = _animationElement.Elements("AnimationStep").ToList();
            if (steps.Count == 0)
            {
                _stepRows.Children.Add(new TextBlock { Text = "No animation steps.", Foreground = Brushes.DimGray });
            }
            else
            {
                for (int index = 0; index < steps.Count; index++)
                {
                    _stepRows.Children.Add(BuildStepRow(steps[index], index));
                }
            }
        }
        finally
        {
            _refreshing = false;
        }
    }

    private Control BuildStepRow(XElement step, int index)
    {
        Border frame = new()
        {
            BorderBrush = new SolidColorBrush(Color.FromRgb(190, 203, 216)),
            BorderThickness = new Thickness(1),
            Background = Brushes.White,
            Padding = new Thickness(10)
        };
        StackPanel body = new()
        {
            Spacing = 6
        };
        frame.Child = body;

        WrapPanel commands = new()
        {
            ItemSpacing = 8,
            LineSpacing = 6
        };
        commands.Children.Add(new TextBlock
        {
            Text = $"Step {index + 1}",
            FontWeight = FontWeight.SemiBold,
            VerticalAlignment = VerticalAlignment.Center
        });
        commands.Children.Add(Button("Edit XML...", () => EditStepSource(step, index)));
        commands.Children.Add(Button("Remove", () =>
        {
            step.Remove();
            MarkDirty();
            RefreshUi();
        }));
        body.Children.Add(commands);

        TextBox duration = new()
        {
            Text = ReadChild(step, "Duration", "0")
        };
        duration.TextChanged += (_, _) =>
        {
            EnsureChild(step, "Duration").Value = duration.Text?.Trim() ?? string.Empty;
            MarkDirty();
        };
        body.Children.Add(Field("Duration Seconds", duration));

        string variables = string.Join(", ", step.Elements()
            .Where(static element => !string.Equals(element.Name.LocalName, "Duration", StringComparison.OrdinalIgnoreCase))
            .Select(static element => element.Name.LocalName)
            .Distinct(StringComparer.OrdinalIgnoreCase));
        body.Children.Add(new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(variables) ? "Variables: none" : $"Variables: {variables}",
            Foreground = Brushes.DimGray,
            TextWrapping = TextWrapping.Wrap
        });
        return frame;
    }

    private void AddStep()
    {
        _animationElement.Add(new XElement("AnimationStep", new XElement("Duration", "0.25")));
        MarkDirty();
        RefreshUi();
    }

    private void EditClipSource()
    {
        SkinElementSourceWindow window = new(
            $"Animation XML - {ClipName()}",
            $"Animation XML - {ClipName()}",
            _animationElement.ToString(SaveOptions.DisableFormatting),
            ApplyClipSource);
        window.Show(this);
    }

    private string? ApplyClipSource(string source)
    {
        if (!TryParseElement(source, "Animation", out XElement? replacement, out string error))
        {
            return error;
        }

        string incomingName = ReadChild(replacement!, "Name");
        if (!string.Equals(incomingName, ClipName(), StringComparison.OrdinalIgnoreCase))
        {
            return $"Animation name must remain '{ClipName()}'.";
        }

        _animationElement.ReplaceWith(replacement!);
        _animationElement = replacement!;
        MarkDirty();
        RefreshUi();
        return null;
    }

    private void EditStepSource(XElement step, int index)
    {
        SkinElementSourceWindow window = new(
            $"Animation Step XML - {ClipName()}",
            $"Step {index + 1} XML",
            step.ToString(SaveOptions.DisableFormatting),
            source => ApplyStepSource(step, source));
        window.Show(this);
    }

    private string? ApplyStepSource(XElement step, string source)
    {
        if (!TryParseElement(source, "AnimationStep", out XElement? replacement, out string error))
        {
            return error;
        }

        step.ReplaceWith(replacement!);
        MarkDirty();
        RefreshUi();
        return null;
    }

    private bool Save()
    {
        if (!float.TryParse(_delay.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out float delay))
        {
            SetError("Delay must be a number.");
            return false;
        }

        EnsureChild(_animationElement, "Delay").Value = Math.Max(0.0f, delay).ToString("0.###", CultureInfo.InvariantCulture);
        EnsureChild(_animationElement, "Loop").Value = _loop.IsChecked == true ? "True" : "False";
        string aspectConstraint = _aspectConstraint.SelectedItem as string ?? "None";
        if (aspectConstraint == "None")
        {
            _animationElement.Element("AspectRatioConstraint")?.Remove();
        }
        else
        {
            EnsureChild(_animationElement, "AspectRatioConstraint").Value = aspectConstraint;
        }

        string content = _document.ToString(SaveOptions.DisableFormatting);
        string tempPath = Path.Combine(Path.GetTempPath(), "khameleon-animation-" + Guid.NewGuid().ToString("N") + ".kan");
        try
        {
            File.WriteAllText(tempPath, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            UiAnimationLibrary parsed = UiAnimationLoader.LoadFiles([tempPath]);
            if (parsed.Find(ClipName()) is null)
            {
                SetError("Animation XML did not produce the selected clip.");
                return false;
            }

            File.WriteAllText(_filePath, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            _dirty = false;
            _saved();
            _status.Foreground = new SolidColorBrush(Color.FromRgb(45, 107, 65));
            _status.Text = $"Saved {Path.GetFileName(_filePath)}.";
            return true;
        }
        catch (Exception ex)
        {
            SetError($"Could not save animation: {ex.Message}");
            return false;
        }
        finally
        {
            try
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }
            }
            catch
            {
            }
        }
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

    private void ShowUnsavedChangesPrompt()
    {
        if (_closePromptOpen)
        {
            return;
        }

        _closePromptOpen = true;
        UnsavedChangesWindow prompt = new(Path.GetFileName(_filePath), SaveAndClose, CloseAfterPrompt);
        prompt.Closed += (_, _) => _closePromptOpen = false;
        prompt.Show(this);
    }

    private void SaveAndClose()
    {
        if (Save())
        {
            CloseAfterPrompt();
        }
    }

    private void CloseAfterPrompt()
    {
        _allowClose = true;
        Close();
    }

    private static string NormalizeAspectConstraint(string value)
        => value.Trim().ToLowerInvariant() switch
        {
            "horizontal" => "Horizontal",
            "vertical" => "Vertical",
            "both" => "Both",
            _ => "None"
        };

    private void MarkDirty()
    {
        if (!_refreshing)
        {
            _dirty = true;
        }
    }

    private void SetError(string error)
    {
        _status.Foreground = Brushes.Firebrick;
        _status.Text = error;
    }

    private string ClipName() => ReadChild(_animationElement, "Name");

    private static bool TryParseElement(string source, string expectedName, out XElement? element, out string error)
    {
        element = null;
        error = string.Empty;
        try
        {
            element = XElement.Parse(source, LoadOptions.PreserveWhitespace);
        }
        catch (Exception ex)
        {
            error = $"{expectedName} XML could not be parsed: {ex.Message}";
            return false;
        }

        if (!string.Equals(element.Name.LocalName, expectedName, StringComparison.OrdinalIgnoreCase))
        {
            error = $"XML must have an {expectedName} root element.";
            element = null;
            return false;
        }

        return true;
    }

    private static XElement EnsureChild(XElement parent, string name)
    {
        XElement? child = parent.Element(name);
        if (child is not null)
        {
            return child;
        }

        child = new XElement(name);
        parent.Add(child);
        return child;
    }

    private static string ReadChild(XElement parent, string name, string fallback = "")
        => parent.Element(name)?.Value.Trim() ?? fallback;

    private static bool ReadBoolChild(XElement parent, string name)
    {
        string value = ReadChild(parent, name);
        return string.Equals(value, "true", StringComparison.OrdinalIgnoreCase)
            || string.Equals(value, "1", StringComparison.Ordinal);
    }

    private static Control Field(string label, Control input)
    {
        StackPanel stack = new()
        {
            Spacing = 3
        };
        stack.Children.Add(new TextBlock { Text = label, Foreground = Brushes.DimGray });
        stack.Children.Add(input);
        return stack;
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
