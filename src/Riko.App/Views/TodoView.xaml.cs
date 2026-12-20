using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Riko.Core;

namespace Riko.App;

/// <summary>
/// To-do page: today's progress, add, check off (click anywhere on a task, with a little pop),
/// delete, and drag a task anywhere to reorder. Saves after every change.
/// </summary>
public partial class TodoView : UserControl
{
    private const string DragFormat = "Riko.TodoId";

    private TodoList? _list;
    private Action? _save;
    private readonly Dictionary<Guid, FrameworkElement> _rows = new();
    private Guid? _fadeInId;          // the row to fade in on the next render (new or just moved)
    private Point _dragStart;
    private Guid? _pressedId;
    private bool _busy;               // a check or delete animation is running

    /// <summary>Raised after any change.</summary>
    public event Action? Changed;
    /// <summary>Raised when a task gets checked off (Riko is happy about it).</summary>
    public event Action? TaskCompleted;

    public TodoView()
    {
        InitializeComponent();
        EmptyRiko.Source = SpriteAssets.Portrait("idle");
        AddButton.Click += (_, _) => AddTask();
        Input.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) AddTask();
        };
        Input.TextChanged += (_, _) =>
            Placeholder.Visibility = Input.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        ProgressTrack.SizeChanged += (_, _) => DrawProgress(animate: false);

        TwoStep(ClearDoneButton, "Clear finished", () =>
        {
            if (_list is null) return;
            _list.ClearDone();
            AfterChange();
        });
        TwoStep(ClearAllButton, "Clear all", () =>
        {
            if (_list is null) return;
            _list.ClearAll();
            AfterChange();
        });
    }

    /// <summary>
    /// First click: the button turns red and asks "Sure? Click again". A second click within
    /// 3 seconds runs <paramref name="action"/>; otherwise the button calms down again.
    /// </summary>
    private void TwoStep(Button button, string label, Action action)
    {
        var normal = (Style)FindResource("SoftButton");
        var danger = (Style)FindResource("DangerButton");
        var timeout = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };

        void Calm()
        {
            timeout.Stop();
            button.Style = normal;
            button.Content = label;
        }

        timeout.Tick += (_, _) => Calm();
        button.Click += (_, _) =>
        {
            if (button.Style == danger)
            {
                Calm();
                action();
                return;
            }
            button.Style = danger;
            button.Content = "Sure? Click again";
            Motion.FadeIn(button, fromY: 0, seconds: 0.2);
            timeout.Start();
        };
        button.IsVisibleChanged += (_, _) => Calm();   // leaving the page cancels the question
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
        TodoItem? item = _list?.Add(Input.Text);
        if (item is null) return;
        Input.Clear();
        _fadeInId = item.Id;
        AfterChange();
    }

    private void AfterChange()
    {
        _save?.Invoke();
        Render();
        Changed?.Invoke();
    }

    // ------------------------------------------------------------------ drawing

    public void Render()
    {
        if (_list is null) return;
        ListPanel.Children.Clear();
        _rows.Clear();
        foreach (TodoItem item in _list.Ordered())
        {
            FrameworkElement row = Row(item);
            _rows[item.Id] = row;
            ListPanel.Children.Add(row);
            if (item.Id == _fadeInId) Motion.FadeIn(row, fromY: 10, seconds: 0.3);
        }
        _fadeInId = null;

        int open = _list.Items.Count(i => !i.Done);
        CountText.Text = _list.Items.Count == 0 ? "Let's plan something fun"
            : open == 0 ? "All done! I'm so proud of you"
            : open == 1 ? "Just 1 task left, you got this" : $"{open} tasks left, one at a time";
        EmptyState.Visibility = _list.Items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        ClearDoneButton.IsEnabled = _list.Items.Any(i => i.Done);
        ClearAllButton.IsEnabled = _list.Items.Count > 0;
        DrawProgress(animate: true);
    }

    private void DrawProgress(bool animate)
    {
        if (_list is null) return;
        (int done, int total) = _list.Today(DateTime.Now);
        ProgressText.Text = total == 0 ? "Nothing planned today" : $"{done} of {total} done today";
        CheerText.Text = total == 0 ? "" :
            done == total ? "Perfect day!" :
            done * 2 >= total ? "Over halfway!" :
            done > 0 ? "Nice start!" : "Let's go!";
        if (ProgressTrack.ActualWidth <= 0) return;
        double width = total == 0 ? 0 : ProgressTrack.ActualWidth * done / total;
        Motion.AnimateWidth(ProgressBar, width, animate);
    }

    private FrameworkElement Row(TodoItem item)
    {
        var background = new SolidColorBrush(Colors.White);
        var card = new Border
        {
            Background = background,
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(14, 10, 8, 10),
            Cursor = Cursors.Hand,
            ToolTip = item.Done ? "Click to undo" : "Click to check · drag to move",
            Margin = new Thickness(0, 0, 0, 8),
            AllowDrop = !item.Done,
            Tag = item.Id,
        };
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        card.Child = grid;

        var check = new CheckBox
        {
            IsChecked = item.Done,
            Style = (Style)FindResource("RoundCheck"),
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false,       // the whole card is the button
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
            Opacity = 0,
        };
        delete.Click += (_, _) => OnDelete(card, item);

        Grid.SetColumn(check, 0);
        Grid.SetColumn(text, 1);
        Grid.SetColumn(delete, 2);
        grid.Children.Add(check);
        grid.Children.Add(text);
        grid.Children.Add(delete);

        if (item.Done) card.Opacity = 0.75;

        // Anywhere on the card: a click checks the task, pressing and moving drags it.
        card.PreviewMouseLeftButtonDown += (_, e) =>
        {
            if (IsInside(e.OriginalSource as DependencyObject, delete)) return;
            _pressedId = item.Id;
            _dragStart = e.GetPosition(this);
        };
        card.PreviewMouseMove += (_, e) =>
        {
            if (!item.Done) MaybeStartDrag(card, item, e);
        };
        card.MouseLeftButtonUp += (_, e) =>
        {
            if (_pressedId != item.Id) return;   // a drag happened, or the press was on the ✕
            _pressedId = null;
            e.Handled = true;
            if (_busy) return;                   // another task is still animating
            check.IsChecked = !item.Done;        // the circle fills and the tick pops
            OnChecked(card, item);
        };
        card.MouseLeave += (_, _) =>
        {
            if (Mouse.LeftButton != MouseButtonState.Pressed) _pressedId = null;
        };

        // Hover: the card warms up a little and the ✕ appears.
        Color normal = Colors.White, hover = ((SolidColorBrush)FindResource("RowHover")).Color;
        card.MouseEnter += (_, _) =>
        {
            background.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(hover, TimeSpan.FromSeconds(0.15)));
            delete.BeginAnimation(OpacityProperty, Motion.To(0.85, 0.15));
        };
        card.MouseLeave += (_, _) =>
        {
            background.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(normal, TimeSpan.FromSeconds(0.25)));
            delete.BeginAnimation(OpacityProperty, Motion.To(0, 0.25));
        };

        card.DragOver += (_, e) => OnDragOver(item, e);
        card.Drop += (_, e) => e.Handled = true;
        return card;
    }

    private static bool IsInside(DependencyObject? element, DependencyObject container)
    {
        for (; element is not null; element = element is Visual or System.Windows.Media.Media3D.Visual3D
                 ? VisualTreeHelper.GetParent(element) : LogicalTreeHelper.GetParent(element))
            if (element == container) return true;
        return false;
    }

    // ------------------------------------------------------------------ check and delete

    private void OnChecked(FrameworkElement card, TodoItem item)
    {
        if (_list is null || _busy) return;
        bool nowDone = _list.Toggle(item.Id);
        _save?.Invoke();
        if (nowDone) TaskCompleted?.Invoke();
        DrawProgress(animate: true);

        // Let the tick pop, then the task fades and moves to its new place.
        _busy = true;
        var wait = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(nowDone ? 420 : 150) };
        wait.Tick += (_, _) =>
        {
            wait.Stop();
            Motion.FadeOut(card, 0.18, () =>
            {
                _busy = false;
                _fadeInId = item.Id;
                Render();
                Changed?.Invoke();
            });
        };
        wait.Start();
    }

    private void OnDelete(FrameworkElement card, TodoItem item)
    {
        if (_list is null || _busy) return;
        _busy = true;
        Motion.FadeOut(card, 0.18, () =>
        {
            _busy = false;
            _list.Remove(item.Id);
            AfterChange();
        });
    }

    // ------------------------------------------------------------------ drag to reorder

    private void MaybeStartDrag(FrameworkElement card, TodoItem item, MouseEventArgs e)
    {
        if (_pressedId != item.Id || e.LeftButton != MouseButtonState.Pressed || _busy) return;
        Vector moved = e.GetPosition(this) - _dragStart;
        if (Math.Abs(moved.Y) < SystemParameters.MinimumVerticalDragDistance &&
            Math.Abs(moved.X) < SystemParameters.MinimumHorizontalDragDistance) return;

        _pressedId = null;
        card.Opacity = 0.5;
        DragDrop.DoDragDrop(card, new DataObject(DragFormat, item.Id.ToString()), DragDropEffects.Move);
        card.Opacity = 1;                 // the drop happened (or was cancelled)
        _save?.Invoke();
        Changed?.Invoke();
    }

    /// <summary>While dragging over another open task, the dragged one slides into its place.</summary>
    private void OnDragOver(TodoItem target, DragEventArgs e)
    {
        e.Handled = true;
        if (_list is null || target.Done || !e.Data.GetDataPresent(DragFormat) ||
            !Guid.TryParse(e.Data.GetData(DragFormat) as string, out Guid draggedId) || draggedId == target.Id)
        {
            e.Effects = target.Done ? DragDropEffects.None : DragDropEffects.Move;
            return;
        }
        e.Effects = DragDropEffects.Move;

        _list.Move(draggedId, target.Id);
        if (!_rows.TryGetValue(draggedId, out FrameworkElement? row)) return;
        int newIndex = _list.Ordered().TakeWhile(i => i.Id != draggedId).Count();
        ListPanel.Children.Remove(row);
        ListPanel.Children.Insert(Math.Min(newIndex, ListPanel.Children.Count), row);
    }
}
