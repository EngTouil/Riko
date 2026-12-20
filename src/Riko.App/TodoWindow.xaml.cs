using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Riko.Core;

namespace Riko.App;

/// <summary>A small soft to-do list: add, check off, delete. Saves after every change.</summary>
public partial class TodoWindow : Window
{
    private readonly TodoList _list;
    private readonly Action _save;

    public TodoWindow(TodoList list, Action save)
    {
        InitializeComponent();
        _list = list;
        _save = save;

        Portrait.Source = LoadPortrait();
        Render();

        AddButton.Click += (_, _) => AddTask();
        Input.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) AddTask();
        };
        Input.TextChanged += (_, _) =>
            Placeholder.Visibility = Input.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;

        CloseButton.Click += (_, _) => Close();
        Root.MouseLeftButtonDown += (_, e) =>
        {
            if (e.ButtonState == MouseButtonState.Pressed) DragMove();
        };
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) Close();
        };
        Loaded += (_, _) => Input.Focus();
    }

    private void AddTask()
    {
        if (_list.Add(Input.Text) is null) return;
        Input.Clear();
        Changed();
    }

    private void Changed()
    {
        _save();
        Render();
    }

    private void Render()
    {
        ListPanel.Children.Clear();
        foreach (TodoItem item in _list.Ordered()) ListPanel.Children.Add(Row(item));

        int open = _list.Items.Count(i => !i.Done);
        CountText.Text = _list.Items.Count == 0 ? "Add what you want to get done"
            : open == 0 ? "All done!"
            : open == 1 ? "1 task left" : $"{open} tasks left";
        EmptyText.Visibility = _list.Items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private UIElement Row(TodoItem item)
    {
        var row = new Grid { Margin = new Thickness(10, 6, 4, 6) };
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
            _list.Toggle(item.Id);
            Changed();
        };

        var text = new TextBlock
        {
            Text = item.Text,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(12, 0, 8, 0),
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
            _list.Remove(item.Id);
            Changed();
        };

        Grid.SetColumn(check, 0);
        Grid.SetColumn(text, 1);
        Grid.SetColumn(delete, 2);
        row.Children.Add(check);
        row.Children.Add(text);
        row.Children.Add(delete);
        return row;
    }

    private static BitmapSource LoadPortrait()
    {
        var sheet = new BitmapImage();
        sheet.BeginInit();
        sheet.UriSource = new Uri("pack://application:,,,/Assets/riko_focus_1x.png");
        sheet.CacheOption = BitmapCacheOption.OnLoad;
        sheet.EndInit();
        sheet.Freeze();
        var portrait = new CroppedBitmap(sheet, new Int32Rect(0, 0, Math.Min(sheet.PixelWidth, 20), Math.Min(sheet.PixelHeight, 25)));
        portrait.Freeze();
        return portrait;
    }
}
