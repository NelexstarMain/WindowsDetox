using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Blocker.UI.Sdk;

using static Blocker.UI.Controls.Rendering.UiVisuals;

namespace Blocker.UI.Controls.Rendering;

/// <summary>Forms: field layout, submit and footer actions, notes and the individual field controls.</summary>
internal static class FormVisuals
{
    private const double FormFieldGap = 10;

    internal static Control BuildForm(UiVisualBuilder owner, UiForm form)
    {
        var stack = new StackPanel { MaxWidth = 480, HorizontalAlignment = owner.InPopover ? HorizontalAlignment.Stretch : HorizontalAlignment.Left };
        var readers = new List<(string Id, Func<string> Read)>();
        Control? inlineControl = null;

        WrapPanel? checkboxRow = null;
        Grid? compactRow = null;
        foreach (UiFormField field in form.Fields)
        {
            double top = stack.Children.Count == 0 ? 0 : FormFieldGap;
            if (field is UiNoteField note)
            {
                checkboxRow = null;
                compactRow = null;
                Control noteView = BuildNote(note);
                noteView.Margin = new Thickness(0, top, 0, 0);
                stack.Children.Add(noteView);
                continue;
            }

            (Control control, Func<string> read, bool labelled) = BuildField(field);
            AutomationProperties.SetName(control, field.Label);
            AutomationProperties.SetAutomationId(control, field.Id);
            readers.Add((field.Id, read));

            // Consecutive tick boxes (the repeat weekdays) share one wrapping row instead of a tall column.
            if (field is UiCheckboxField)
            {
                compactRow = null;
                if (checkboxRow is null)
                {
                    checkboxRow = new WrapPanel { Margin = new Thickness(0, top, 0, 0) };
                    stack.Children.Add(checkboxRow);
                }

                control.Margin = new Thickness(0, 0, 8, 0);
                control.MinWidth = 0;
                ((CheckBox)control).Padding = new Thickness(4, 0, 0, 0);
                checkboxRow.Children.Add(control);
                continue;
            }

            checkboxRow = null;
            if (field.Style == UiFieldStyle.Compact)
            {
                if (compactRow is null)
                {
                    compactRow = new Grid { Margin = new Thickness(0, top, 0, 0) };
                    compactRow.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                    compactRow.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                    stack.Children.Add(compactRow);
                }

                AddCompact(compactRow, field.Label, control);
                continue;
            }

            compactRow = null;
            var group = new StackPanel { Margin = new Thickness(0, top, 0, 0) };
            bool inlineComposer = form.Fields.Count == 1 && field is UiTextField { Placeholder: { Length: > 0 } } && form.FooterAction is null;
            if (!labelled && !inlineComposer)
            {
                TextBlock label = Caption(field.Label);
                label.Margin = new Thickness(0, 0, 0, 6);
                group.Children.Add(label);
            }

            if (form.Fields.Count == 1 && field is UiTextField or UiNumberField && form.FooterAction is null)
            {
                inlineControl = control;
            }
            else
            {
                group.Children.Add(control);
            }

            stack.Children.Add(group);
        }

        var submit = new Button { Content = form.SubmitLabel, HorizontalAlignment = owner.InPopover ? HorizontalAlignment.Right : HorizontalAlignment.Left, Margin = new Thickness(0, stack.Children.Count == 0 || inlineControl is not null ? 0 : 20, 0, 0) };
        Styled(submit, owner.InPopover ? "Blocker.Button.PrimaryPill" : "Blocker.Button.Primary");
        AutomationProperties.SetAutomationId(submit, form.Id);
        submit.Tag = UiVisualBuilder.FormSubmitTag;
        string formId = form.Id;
        submit.Click += (_, _) =>
        {
            var values = new Dictionary<string, string>(readers.Count, StringComparer.Ordinal);
            foreach ((string id, Func<string> read) in readers)
            {
                values[id] = read();
            }

            owner.Raise(UiAction.Submit(formId, values));
        };
        if (inlineControl is not null)
        {
            // One field and its button share a line: the field takes the width, the button stays at its right end.
            stack.HorizontalAlignment = HorizontalAlignment.Stretch;
            var line = new Grid();
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            inlineControl.VerticalAlignment = VerticalAlignment.Center;
            submit.Margin = new Thickness(12, 0, 0, 0);
            Grid.SetColumn(submit, 1);
            line.Children.Add(inlineControl);
            line.Children.Add(submit);
            ((StackPanel)stack.Children[0]).Children.Add(line);
        }
        else if (form.FooterAction is { } footerAction)
        {
            stack.Children.Add(BuildFooter(owner, footerAction, submit));
        }
        else
        {
            stack.Children.Add(submit);
        }

        return LeftFrame(stack, 480);
    }

    // The footer is one element, tagged like a lone submit button, so a host can pin it below a scrolling form.
    // In a floating card the link sits at the left and the submit button at the right; elsewhere both stay at the left.
    internal static Control BuildFooter(UiVisualBuilder owner, UiButton action, Button submit)
    {
        Control link = ControlVisuals.BuildButton(owner, action);
        BindResource(link, TemplatedControl.ForegroundProperty, "Blocker.Accent.Text");
        link.VerticalAlignment = VerticalAlignment.Center;
        submit.VerticalAlignment = VerticalAlignment.Center;
        var footer = new Grid { Tag = UiVisualBuilder.FormSubmitTag };
        if (owner.InPopover)
        {
            submit.Margin = new Thickness(0);
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(submit, 1);
        }
        else
        {
            submit.Margin = new Thickness(0);
            link.Margin = new Thickness(12, 0, 0, 0);
            footer.Margin = new Thickness(0, 20, 0, 0);
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(link, 1);
        }

        footer.Children.Add(link);
        footer.Children.Add(submit);
        return footer;
    }

    internal static Control BuildNote(UiNoteField note)
    {
        var row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        if (note.Icon is { } icon)
        {
            PathIcon symbol = Icon(icon, 18, "Blocker.Text.Secondary");
            symbol.Margin = new Thickness(0, 2, 12, 0);
            symbol.VerticalAlignment = VerticalAlignment.Top;
            row.Children.Add(symbol);
        }

        var texts = new StackPanel();
        Grid.SetColumn(texts, 1);
        texts.Children.Add(Styled(new TextBlock { Text = note.Text }, "Blocker.Text.Body"));
        if (!string.IsNullOrEmpty(note.Detail))
        {
            TextBlock detail = Caption(note.Detail);
            detail.Margin = new Thickness(0, 2, 0, 0);
            BindResource(detail, TextBlock.ForegroundProperty, "Blocker.Text.Muted");
            texts.Children.Add(detail);
        }

        row.Children.Add(texts);
        AutomationProperties.SetName(row, note.Label);
        AutomationProperties.SetAutomationId(row, note.Id);
        return row;
    }

    // Compact fields share one line: [label over input] - [label over input]; the dash sits level with the inputs.
    internal static void AddCompact(Grid row, string label, Control control)
    {
        if (row.ColumnDefinitions.Count > 0)
        {
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var dash = new TextBlock { Text = "–", Margin = new Thickness(10, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
            BindResource(dash, TextBlock.ForegroundProperty, "Blocker.Text.Secondary");
            Grid.SetRow(dash, 1);
            Grid.SetColumn(dash, row.ColumnDefinitions.Count - 1);
            row.Children.Add(dash);
        }

        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        int column = row.ColumnDefinitions.Count - 1;
        TextBlock caption = Caption(label);
        caption.Margin = new Thickness(0, 0, 0, 4);
        Grid.SetColumn(caption, column);
        Grid.SetRow(control, 1);
        Grid.SetColumn(control, column);
        row.Children.Add(caption);
        row.Children.Add(control);
    }

    internal static (Control Control, Func<string> Read, bool Labelled) BuildField(UiFormField field)
    {
        switch (field)
        {
            case UiTextField { Style: UiFieldStyle.Title } title:
                var titleBox = new TextBox { Text = title.Value, MaxLength = title.MaxLength, Tag = title.Placeholder ?? string.Empty };
                Styled(titleBox, "Blocker.TextBox.Title");
                return (titleBox, () => titleBox.Text, true);

            case UiTextField text:
                var box = new TextBox { Text = text.Value, MaxLength = text.MaxLength, PlaceholderText = text.Placeholder ?? string.Empty };
                return (box, () => box.Text, false);

            case UiNumberField number:
                var numberBox = new NumericUpDown
                {
                    Minimum = (decimal)number.Minimum,
                    Maximum = (decimal)number.Maximum,
                    Increment = (decimal)number.Step,
                    FormatString = "F" + DecimalPlaces(number.Step).ToString(CultureInfo.InvariantCulture),
                    Value = (decimal)Math.Clamp(number.Value, number.Minimum, number.Maximum),
                };
                return (numberBox, () => Math.Clamp(numberBox.Value is { } value ? (double)value : number.Value, number.Minimum, number.Maximum).ToString("R", CultureInfo.InvariantCulture), false);

            case UiSelectField { Style: UiFieldStyle.Chips } chips:
                return BuildChips(chips);

            case UiSelectField select:
                var combo = new ComboBox
                {
                    ItemsSource = select.Options,
                    ItemTemplate = new FuncDataTemplate<UiOption>((option, _) => new TextBlock { Text = option?.Label }),
                    SelectedItem = select.Options.FirstOrDefault(option => option.Value == select.SelectedValue),
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                };
                return (combo, () => (combo.SelectedItem as UiOption)?.Value ?? string.Empty, false);

            case UiCheckboxField check:
                var checkBox = new CheckBox { Content = check.Label, IsChecked = check.IsChecked };
                return (checkBox, () => checkBox.IsChecked == true ? "true" : "false", true);

            default:
                return (Caption("Unsupported field."), () => string.Empty, true);
        }
    }

    internal static (Control Control, Func<string> Read, bool Labelled) BuildChips(UiSelectField select)
    {
        string group = "chips-" + select.Id;
        var panel = new WrapPanel();
        string selected = select.SelectedValue ?? select.Options[0].Value;
        foreach (UiOption option in select.Options)
        {
            var chip = new RadioButton { Content = option.Label, GroupName = group, Tag = option.Value, IsChecked = option.Value == selected, Margin = new Thickness(0, 0, 8, 0) };
            Styled(chip, "Blocker.Chip");
            chip.IsCheckedChanged += (_, _) =>
            {
                if (chip.IsChecked == true)
                {
                    selected = option.Value;
                }
            };
            panel.Children.Add(chip);
        }

        return (panel, () => selected, true);
    }

    internal static int DecimalPlaces(double step)
    {
        for (int digits = 0; digits < 6; digits++)
        {
            double scaled = step * Math.Pow(10, digits);
            if (Math.Abs(scaled - Math.Round(scaled)) < 1e-9)
            {
                return digits;
            }
        }

        return 6;
    }
}
