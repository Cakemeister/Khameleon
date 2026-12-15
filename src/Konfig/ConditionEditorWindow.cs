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
using Avalonia.Layout;
using Avalonia.Media;
using Khameleon.LibCore.UI;

namespace Konfig;

internal sealed class ConditionEditorWindow : Window
{
    private static readonly string[] FrontendStateValues =
    [
        "STARTUP",
        "NORMAL",
        "LAUNCHING",
        "LAUNCHED",
        "SHUTDOWN"
    ];

    private readonly UIObject _object;
    private readonly Action _changed;
    private readonly StackPanel _clausesPanel = new() { Spacing = 8 };
    private readonly TextBlock _status = new();
    private readonly TextBox _rawCondition = new()
    {
        AcceptsReturn = true,
        AcceptsTab = true,
        MinHeight = 74,
        TextWrapping = TextWrapping.Wrap,
        FontFamily = FontFamily.Parse("Consolas, Menlo, monospace")
    };
    private readonly CheckBox _useConditionalDisplay = new() { Content = "Use Conditional Display" };
    private readonly ComboBox _joinOperator = new();
    private ConditionEditorDocument _document = new();
    private bool _refreshing;

    public ConditionEditorWindow(UIObject obj, Action changed)
    {
        _object = obj;
        _changed = changed;
        Title = "Condition Editor";
        Width = 920;
        Height = 720;
        MinWidth = 720;
        MinHeight = 520;
        Background = Brushes.WhiteSmoke;
        LoadDocument();
        BuildUi();
        RefreshUi();
    }

    private void LoadDocument()
    {
        _document = SkinConditionExpressionCodec.Parse(_object.Condition, out bool usedFallback);
        if (_document.UseConditionalDisplay && _document.Clauses.Count == 0)
        {
            _document.Clauses.Add(SkinConditionExpressionCodec.CreateDefaultClause());
        }

        _status.Text = usedFallback
            ? "This condition could not be decomposed automatically. Edit the raw expression or rebuild it with the rules below."
            : string.Empty;
        _status.Foreground = usedFallback ? Brushes.Firebrick : Brushes.DimGray;
    }

    private void BuildUi()
    {
        DockPanel shell = new()
        {
            Margin = new Thickness(14)
        };
        Content = shell;

        StackPanel header = new()
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            Margin = new Thickness(0, 0, 0, 10)
        };
        header.Children.Add(new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(_object.Name) ? "Condition Editor" : $"Condition Editor - {_object.Name}",
            FontSize = 22,
            FontWeight = FontWeight.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(29, 46, 64)),
            VerticalAlignment = VerticalAlignment.Center
        });
        header.Children.Add(Button("Close", Close));
        DockPanel.SetDock(header, Dock.Top);
        shell.Children.Add(header);

        StackPanel top = new()
        {
            Spacing = 8
        };
        top.Children.Add(_status);
        top.Children.Add(_useConditionalDisplay);
        _useConditionalDisplay.PropertyChanged += (_, args) =>
        {
            if (_refreshing || args.Property != CheckBox.IsCheckedProperty)
            {
                return;
            }

            _document.UseConditionalDisplay = _useConditionalDisplay.IsChecked == true;
            if (_document.UseConditionalDisplay && _document.Clauses.Count == 0)
            {
                _document.Clauses.Add(SkinConditionExpressionCodec.CreateDefaultClause());
            }

            ApplyDocumentCondition();
            RefreshUi();
        };
        DockPanel.SetDock(top, Dock.Top);
        shell.Children.Add(top);

        StackPanel body = new()
        {
            Spacing = 12
        };
        body.Children.Add(BuildRulesPanel());
        body.Children.Add(BuildRawPanel());
        shell.Children.Add(new ScrollViewer { Content = body });
    }

    private Control BuildRulesPanel()
    {
        StackPanel panel = new()
        {
            Spacing = 8
        };
        panel.Children.Add(SectionTitle("Rules"));

        Grid logicRow = new()
        {
            ColumnDefinitions = new ColumnDefinitions("160,*"),
            ColumnSpacing = 8
        };
        logicRow.Children.Add(new TextBlock { Text = "Match Logic", VerticalAlignment = VerticalAlignment.Center, Foreground = Brushes.DimGray });
        _joinOperator.ItemsSource = Enum.GetValues<ConditionJoinOperator>();
        _joinOperator.SelectionChanged += (_, _) =>
        {
            if (_refreshing)
            {
                return;
            }

            if (_joinOperator.SelectedItem is ConditionJoinOperator selected)
            {
                _document.JoinOperator = selected;
                ApplyDocumentCondition();
            }
        };
        Grid.SetColumn(_joinOperator, 1);
        logicRow.Children.Add(_joinOperator);
        panel.Children.Add(logicRow);

        panel.Children.Add(_clausesPanel);

        StackPanel buttons = new()
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8
        };
        buttons.Children.Add(Button("Add Condition", () =>
        {
            _document.UseConditionalDisplay = true;
            _document.Clauses.Add(SkinConditionExpressionCodec.CreateDefaultClause());
            ApplyDocumentCondition();
            RefreshUi();
        }));
        buttons.Children.Add(Button("Clear Conditions", () =>
        {
            _document.Clauses.Clear();
            _document.UseConditionalDisplay = false;
            ApplyDocumentCondition();
            RefreshUi();
        }));
        panel.Children.Add(buttons);

        return Card(panel);
    }

    private Control BuildRawPanel()
    {
        StackPanel panel = new()
        {
            Spacing = 8
        };
        panel.Children.Add(SectionTitle("Raw Expression"));
        panel.Children.Add(_rawCondition);
        _rawCondition.TextChanged += (_, _) =>
        {
            if (_refreshing)
            {
                return;
            }

            _object.Condition = _rawCondition.Text?.Trim() ?? string.Empty;
            _object.Dirty = true;
            _changed();
        };
        panel.Children.Add(Button("Parse Raw Expression", () =>
        {
            _object.Condition = _rawCondition.Text?.Trim() ?? string.Empty;
            LoadDocument();
            RefreshUi();
            _object.Dirty = true;
            _changed();
        }));
        return Card(panel);
    }

    private void RefreshUi()
    {
        _refreshing = true;
        try
        {
            _useConditionalDisplay.IsChecked = _document.UseConditionalDisplay;
            _joinOperator.SelectedItem = _document.JoinOperator;
            _rawCondition.Text = _object.Condition;
            _clausesPanel.Children.Clear();

            if (!_document.UseConditionalDisplay)
            {
                _clausesPanel.Children.Add(new TextBlock
                {
                    Text = "Conditional display is disabled for this object.",
                    Foreground = Brushes.DimGray
                });
                return;
            }

            if (_document.Clauses.Count == 0)
            {
                _clausesPanel.Children.Add(new TextBlock
                {
                    Text = "No conditions yet. Add one to start.",
                    Foreground = Brushes.DimGray
                });
                return;
            }

            for (int i = 0; i < _document.Clauses.Count; i++)
            {
                _clausesPanel.Children.Add(BuildClauseRow(i, _document.Clauses[i]));
            }
        }
        finally
        {
            _refreshing = false;
        }
    }

    private Control BuildClauseRow(int index, ConditionClauseDocument clause)
    {
        Grid row = new()
        {
            ColumnDefinitions = new ColumnDefinitions("150,160,130,*,86"),
            ColumnSpacing = 8
        };

        ComboBox variable = new()
        {
            ItemsSource = Enum.GetValues<ConditionVariableKind>(),
            SelectedItem = clause.VariableKind
        };
        variable.SelectionChanged += (_, _) =>
        {
            if (_refreshing)
            {
                return;
            }

            if (variable.SelectedItem is ConditionVariableKind selected)
            {
                clause.VariableKind = selected;
                if (selected == ConditionVariableKind.FrontendState && string.IsNullOrWhiteSpace(clause.Value))
                {
                    clause.Value = "NORMAL";
                }

                ApplyDocumentCondition();
                RefreshUi();
            }
        };
        row.Children.Add(variable);

        Control customOrSpacer;
        if (clause.VariableKind == ConditionVariableKind.Custom)
        {
            TextBox custom = new()
            {
                Text = clause.CustomVariableName,
                PlaceholderText = "Variable name"
            };
            custom.TextChanged += (_, _) =>
            {
                if (_refreshing)
                {
                    return;
                }

                clause.CustomVariableName = custom.Text?.Trim() ?? string.Empty;
                ApplyDocumentCondition();
            };
            customOrSpacer = custom;
        }
        else
        {
            customOrSpacer = new TextBlock
            {
                Text = GetVariableTokenHint(clause.VariableKind),
                Foreground = Brushes.DimGray,
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        Grid.SetColumn(customOrSpacer, 1);
        row.Children.Add(customOrSpacer);

        ComboBox comparison = new()
        {
            ItemsSource = Enum.GetValues<ConditionComparisonOperator>(),
            SelectedItem = clause.ComparisonOperator
        };
        comparison.SelectionChanged += (_, _) =>
        {
            if (_refreshing)
            {
                return;
            }

            if (comparison.SelectedItem is ConditionComparisonOperator selected)
            {
                clause.ComparisonOperator = selected;
                ApplyDocumentCondition();
            }
        };
        Grid.SetColumn(comparison, 2);
        row.Children.Add(comparison);

        Control valueControl;
        if (clause.VariableKind == ConditionVariableKind.FrontendState)
        {
            ComboBox value = new()
            {
                ItemsSource = FrontendStateValues,
                SelectedItem = string.IsNullOrWhiteSpace(clause.Value) ? "NORMAL" : clause.Value
            };
            value.SelectionChanged += (_, _) =>
            {
                if (_refreshing)
                {
                    return;
                }

                if (value.SelectedItem is string selected)
                {
                    clause.Value = selected;
                    ApplyDocumentCondition();
                }
            };
            valueControl = value;
        }
        else
        {
            TextBox value = new()
            {
                Text = clause.Value,
                PlaceholderText = "Value"
            };
            value.TextChanged += (_, _) =>
            {
                if (_refreshing)
                {
                    return;
                }

                clause.Value = value.Text?.Trim() ?? string.Empty;
                ApplyDocumentCondition();
            };
            valueControl = value;
        }

        Grid.SetColumn(valueControl, 3);
        row.Children.Add(valueControl);

        Button remove = Button("Remove", () =>
        {
            if (index >= 0 && index < _document.Clauses.Count)
            {
                _document.Clauses.RemoveAt(index);
                ApplyDocumentCondition();
                RefreshUi();
            }
        });
        Grid.SetColumn(remove, 4);
        row.Children.Add(remove);

        return row;
    }

    private void ApplyDocumentCondition()
    {
        _object.Condition = SkinConditionExpressionCodec.Build(_document);
        _object.Dirty = true;
        _refreshing = true;
        try
        {
            _rawCondition.Text = _object.Condition;
        }
        finally
        {
            _refreshing = false;
        }

        _changed();
    }

    private static string GetVariableTokenHint(ConditionVariableKind kind)
        => kind switch
        {
            ConditionVariableKind.FrontendState => "__FRONTEND_STATE__",
            ConditionVariableKind.EmulatorText => "__E_TEXT__",
            ConditionVariableKind.CategoryText => "__C_TEXT__",
            ConditionVariableKind.GameRomName => "__G_ROMNAME__",
            ConditionVariableKind.GameDescription => "__G_DESCRIPTION__",
            _ => string.Empty
        };

    private static TextBlock SectionTitle(string text)
        => new()
        {
            Text = text,
            FontSize = 18,
            FontWeight = FontWeight.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(29, 46, 64))
        };

    private static Border Card(Control child)
        => new()
        {
            BorderBrush = new SolidColorBrush(Color.FromRgb(190, 203, 216)),
            BorderThickness = new Thickness(1),
            Background = Brushes.White,
            Padding = new Thickness(12),
            Child = child
        };

    private static Button Button(string text, Action action)
    {
        Button button = new()
        {
            Content = text,
            Padding = new Thickness(12, 6),
            MinWidth = 80
        };
        button.Click += (_, _) => action();
        return button;
    }
}
