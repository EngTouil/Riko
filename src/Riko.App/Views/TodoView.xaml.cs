using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Riko.Core;

namespace Riko.App;

/// <summary>To-do page: add, check off, delete. Saves after every change.</summary>
public partial class TodoView : UserControl
{
    private TodoList? _list;
    private Action? _save;

    /// <summary>Raised after any change, so the Home page can refresh too.</summary>
    public event Action? Changed;

    public TodoView()
    {
        InitializeComponent();
        AddButton.Click += (_, _) => AddTask();
        Input.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) AddTask();
        };
        Input.TextChanged += (_, _) =>
            Placeholder.Visibility = Input.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    public void Attach(TodoList list, Action save)
    {
        _list = list;
        _save = save;
        Render();
    }

    public void FocusInput() => Input.Focus();

    private void AddTask()
    {
        if (_list?.Add(Input.Text) is null) return;
        Input.Clear();
        AfterChange();
    }

    private void AfterChange()
    {
        _save?.Invoke();
        Render();
        Changed?.Invoke();
    }

    public void Render()
    {
        if (_list is null) return;
        ListPanel.Children.Clear();
        foreach (TodoItem item in _list.Ordered()) ListPanel.Children.Add(Row(item));

        int open = _list.Items.Count(i => !i.Done);
        CountText.Text = _list.Items.Count == 0 ? "Write down what you want to get done"
            : open == 0 ? "All done!"
            : open == 1 ? "1 task left" : $"{open} tasks left";
        EmptyText.Visibility = _list.Items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private UIElement Row(TodoItem item)
    {
        var row = new Grid { Margin = new Thickness(12, 7, 6, 7) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var check = new CheckBox
        {
            IsChecked = item.Done,
            Style = (Style)FindResource("RoundCheck"),
            VerticalAlignment = VerticalAlignment.Center,
        };
        check.Click += (_, _) =>
        {
            _list!.Toggle(item.Id);
            AfterChange();
        };

        var text = new TextBlock
        {
            Text = item.Text,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(14, 0, 8, 0),
            FontSize = 14,
            Foreground = (Brush)FindResource(item.Done ? "Muted" : "Ink"),
        };
        if (item.Done) text.TextDecorations = TextDecorations.Strikethrough;

        var delete = new Button
        {
            Style = (Style)FindResource("Round"),
            ToolTip = "Delete",
            VerticalAlignment = VerticalAlignment.Center,
            Opacity = 0.7,
        };
        delete.Click += (_, _) =>
        {
            _list!.Remove(item.Id);
            AfterChange();
        };

        Grid.SetColumn(check, 0);
        Grid.SetColumn(text, 1);
        Grid.SetColumn(delete, 2);
        row.Children.Add(check);
        row.Children.Add(text);
        row.Children.Add(delete);
        return row;
    }
}
