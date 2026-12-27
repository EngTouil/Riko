using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Riko.Core;

namespace Riko.App;

/// <summary>Small pieces in the app's style, for the parts that are built in code.</summary>
public static class Soft
{
    public static TextBlock Text(string text, string color = "Ink", double size = 14, bool bold = false)
    {
        var block = new TextBlock { Text = text, FontSize = size, TextWrapping = TextWrapping.Wrap };
        if (bold) block.FontWeight = FontWeights.SemiBold;
        block.SetResourceReference(TextBlock.ForegroundProperty, color);
        return block;
    }

    public static Button Button(string text, string style, Action click)
    {
        var button = new Button { Content = text, Style = (Style)Application.Current.FindResource(style) };
        button.Click += (_, _) => click();
        return button;
    }

    /// <summary>A text box in a soft rounded box, with a gray hint while it is empty.</summary>
    public static Border Input(out TextBox box, string hint, double width = double.NaN, int max = 200)
    {
        var input = new TextBox { Background = Brushes.Transparent, BorderThickness = new Thickness(0), VerticalAlignment = VerticalAlignment.Center, FontSize = 13.5, MaxLength = max };
        input.SetResourceReference(Control.ForegroundProperty, "Ink");
        input.SetResourceReference(TextBox.CaretBrushProperty, "Ink");
        AutomationProperties.SetName(input, hint);
        TextBlock words = Text(hint, "Muted", 13.5);
        words.TextWrapping = TextWrapping.NoWrap;
        words.VerticalAlignment = VerticalAlignment.Center;
        words.Margin = new Thickness(2, 0, 0, 0);
        words.IsHitTestVisible = false;
        input.TextChanged += (_, _) => words.Visibility = input.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        var frame = new Border { CornerRadius = new CornerRadius(12), Height = 38, Width = width, Padding = new Thickness(12, 0, 12, 0), Cursor = Cursors.IBeam, Child = new Grid { Children = { words, input } } };
        frame.SetResourceReference(Border.BackgroundProperty, "Soft");
        frame.MouseLeftButtonDown += (_, e) => { input.Focus(); e.Handled = true; };
        box = input;
        return frame;
    }
}

/// <summary>Your birthday: a day and a month, never the year.</summary>
public sealed class BirthdayPicker : StackPanel
{
    private static readonly string[] Months = { "January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December" };

    private readonly TextBox _day;
    private readonly Button _month;
    private int _chosen;
    private bool _showing;

    /// <summary>Month and day; 0 and 0 while it isn't complete.</summary>
    public event Action<int, int>? Picked;

    public BirthdayPicker()
    {
        Orientation = Orientation.Horizontal;
        Children.Add(Soft.Input(out _day, "Day", 64, max: 2));
        _month = Soft.Button("Month", "SoftButton", ChooseMonth);
        _month.FontSize = 13.5;
        _month.MinWidth = 116;
        _month.Margin = new Thickness(8, 0, 0, 0);
        Children.Add(_month);
        _day.TextChanged += (_, _) =>
        {
            string digits = new(_day.Text.Where(char.IsAsciiDigit).ToArray());
            if (digits != _day.Text) { _day.Text = digits; _day.CaretIndex = digits.Length; return; }
            Tell();
        };
        _day.LostFocus += (_, _) => { if (_day.Text.Length > 0) Tidy(); };
    }

    public void Show(int month, int day)
    {
        if (_day.IsKeyboardFocusWithin) return;      // you are typing
        _showing = true;
        _chosen = month;
        _month.Content = month > 0 ? Months[month - 1] : "Month";
        _day.Text = day > 0 ? day.ToString() : "";
        _showing = false;
    }

    private void ChooseMonth() => SoftMenu.Show(_month, atMouse: false, Months.Select((name, i) => new MenuChoice(name, () =>
    {
        _chosen = i + 1;
        _month.Content = name;
        Tidy();
        Tell();
        if (_day.Text.Length == 0) _day.Focus();
    })), columns: 3);

    /// <summary>31 April becomes 30 April.</summary>
    private void Tidy()
    {
        if (!int.TryParse(_day.Text, out int day)) return;
        int right = Math.Clamp(day, 1, Birthdays.DaysIn(_chosen));
        if (right != day) _day.Text = right.ToString();
    }

    private void Tell()
    {
        if (_showing) return;
        bool complete = int.TryParse(_day.Text, out int day) && _chosen > 0 && day >= 1 && day <= Birthdays.DaysIn(_chosen);
        if (complete) Picked?.Invoke(_chosen, day);
        else if (_day.Text.Length == 0) Picked?.Invoke(0, 0);
    }
}
