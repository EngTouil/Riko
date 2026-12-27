using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Riko.Core;

namespace Riko.App;

/// <summary>
/// To-do page: today's progress, add (or paste a list), and one card per task. Click a card to check it,
/// drag it to move it; the star, focus and "..." buttons come up under the mouse. Finished tasks wait
/// behind "Finished", and whatever you delete can be taken back for 5 seconds. Saves after every change.
/// </summary>
public partial class TodoView : UserControl
{
    private const string StarIcon = "M7,0.5 L9,4.9 L13.7,5.4 L10.2,8.6 L11.2,13.3 L7,10.9 L2.8,13.3 L3.8,8.6 L0.3,5.4 L5,4.9 Z";
    private const string FocusIcon = "M6.5,0.5 A6,6 0 1 1 6.49,0.5 Z M6.5,3.4 L6.5,6.7 L8.9,8.2";
    internal const string DotsIcon = "M0,1 A1,1 0 1 1 2,1 A1,1 0 1 1 0,1 Z M5,1 A1,1 0 1 1 7,1 A1,1 0 1 1 5,1 Z M10,1 A1,1 0 1 1 12,1 A1,1 0 1 1 10,1 Z";

    private TodoList? _list;
    private Action? _save;
    private readonly Dictionary<Guid, FrameworkElement> _rows = new();
    private readonly HashSet<Guid> _fadeIn = new();       // rows to fade in on the next render (new or just moved)
    private Point _dragStart;
    private Guid? _pressedId;
    private Guid? _editing;
    private bool _busy;               // a check or delete animation is running
    private bool _showFinished;
    private TodoList.Removed? _removed;
    private readonly DispatcherTimer _undoTime = new() { Interval = TimeSpan.FromSeconds(5) };

    /// <summary>Raised after any change.</summary>
    public event Action? Changed;
    /// <summary>Raised when a task gets checked off (Riko is happy about it).</summary>
    public event Action? TaskCompleted;
    /// <summary>"Focus on this": over to the Focus page with this task picked.</summary>
    public event Action<TodoItem>? FocusRequested;
    /// <summary>Somebody wrote his name.</summary>
    public event Action? RikoCalled;

    public TodoView()
    {
        InitializeComponent();
        Notepad.Source = SpriteAssets.Picture("notepad.png");
        SetIcon(MoreButton, DotsIcon, filled: true);
        AddButton.Click += (_, _) => AddTask();
        InputBox.MouseLeftButtonDown += (_, e) => { Input.Focus(); e.Handled = true; };      // the whole box is yours to click
        Input.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) AddTask();
        };
        Input.TextChanged += (_, _) =>
            Placeholder.Visibility = Input.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        DataObject.AddPastingHandler(Input, OnPaste);
        ProgressTrack.SizeChanged += (_, _) => DrawProgress(animate: false);
        MoreButton.Click += (_, _) => SoftMenu.Show(MoreButton, atMouse: false, new[]
        {
            new MenuChoice("Hold to clear finished", () => TakeOut(i => i.Done), Hold: true, On: _list?.Items.Any(i => i.Done) == true),
            new MenuChoice("Hold to clear everything", () => TakeOut(_ => true), Danger: true, Hold: true, On: _list?.Items.Count > 0),
        });
        FinishedHeader.MouseLeftButtonUp += (_, _) => FoldFinished(!_showFinished);
        // The scroll bar sits next to the cards and doesn't make them narrower.
        Scroller.ScrollChanged += (_, _) =>
            Everything.Margin = new Thickness(0, 0, Scroller.ComputedVerticalScrollBarVisibility == Visibility.Visible ? 4 : 12, 0);
        UndoButton.Click += (_, _) => Undo();
        _undoTime.Tick += (_, _) => HideUndo();
    }

    public void Attach(TodoList list, Action save)
    {
        _list = list;
        _save = save;
        Render();
    }

    public void FocusInput() => Input.Focus();

    // ------------------------------------------------------------------ add

    private void AddTask()
    {
        if (Input.Text.Trim().Equals("riko", StringComparison.OrdinalIgnoreCase))
        {
            Input.Clear();
            RikoCalled?.Invoke();
            return;
        }
        TodoItem? item = _list?.Add(Input.Text);
        if (item is null) return;
        Input.Clear();
        RikoSounds.Play(RikoSound.Card);
        _fadeIn.Add(item.Id);
        AfterChange();
        SmoothScroll.Stop(Scroller);
        Scroller.ScrollToTop();
    }

    /// <summary>A pasted list becomes one task per line. A single line is just text.</summary>
    private void OnPaste(object sender, DataObjectPastingEventArgs e)
    {
        if (_list is null || e.DataObject.GetData(DataFormats.UnicodeText) is not string text || !text.Trim().Contains('\n')) return;
        e.CancelCommand();
        foreach (TodoItem item in _list.AddLines(text)) _fadeIn.Add(item.Id);
        RikoSounds.Play(RikoSound.Card);
        AfterChange();
        SmoothScroll.Stop(Scroller);
        Scroller.ScrollToTop();
    }

    private void AfterChange()
    {
        _save?.Invoke();
        Render();
        Changed?.Invoke();
    }

    // ------------------------------------------------------------------ drawing

    /// <summary>When you come back to the page: builds the cards again only if something on them is different.</summary>
    public void Refresh()
    {
        if (_editing is not null || _shown != Looks()) Render();
    }

    private string _shown = "";

    /// <summary>Everything the cards show, in one line.</summary>
    private string Looks() => _list is null ? "" :
        $"{Theme.IsDark} {DateTime.Today:d} {_showFinished}|" + string.Join('|', _list.Items.Select(i => $"{i.Id} {i.Done} {i.Starred} {i.FocusMinutes} {i.DoneAt:d} {i.Text}"));

    public void Render()
    {
        if (_list is null) return;
        if (_list.TidyUp(DateTime.Now)) _save?.Invoke();
        _shown = Looks();
        _editing = null;
        ListPanel.Children.Clear();
        FinishedPanel.Children.Clear();
        _rows.Clear();
        List<TodoItem> open = _list.Open().ToList(), finished = _list.Finished().ToList();
        foreach (TodoItem item in open) Place(item, ListPanel);
        if (_showFinished)
            foreach (TodoItem item in finished) Place(item, FinishedPanel);
        _fadeIn.Clear();

        FinishedText.Text = $"Finished ({finished.Count})";
        FinishedHeader.Visibility = finished.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        FinishedPanel.Visibility = _showFinished && finished.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        FinishedArrow.Angle = _showFinished ? 90 : 0;
        EmptyState.Visibility = open.Count == 0 && FinishedPanel.Visibility != Visibility.Visible ? Visibility.Visible : Visibility.Collapsed;
        EmptyTitle.Text = finished.Count > 0 ? "All done!" : "Nothing here yet";
        EmptyText.Text = finished.Count > 0 ? "I'm so proud of you" : "Add a task and I'll cheer you on";
        DrawProgress(animate: true);

        void Place(TodoItem item, Panel panel)
        {
            FrameworkElement row = Row(item);
            _rows[item.Id] = row;
            panel.Children.Add(row);
            if (_fadeIn.Contains(item.Id)) Motion.FadeIn(row, fromY: 10, seconds: 0.3);
        }
    }

    private void FoldFinished(bool show)
    {
        _showFinished = show;
        Render();
        FinishedArrow.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(show ? 0 : 90, show ? 90 : 0, TimeSpan.FromSeconds(0.2)) { FillBehavior = FillBehavior.Stop });
        if (show) Motion.FadeIn(FinishedPanel, fromY: -6, seconds: 0.25);
        RikoSounds.Play(RikoSound.Page);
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

    internal static void SetIcon(Button button, string icon, bool filled = false, string color = "Muted")
    {
        button.Tag = icon;
        button.SetResourceReference(ForegroundProperty, color);
        if (filled) button.SetResourceReference(BackgroundProperty, color);
    }

    private Button IconButton(string icon, string tip, Action click, bool filled = false, string color = "Muted")
    {
        var button = new Button { Style = (Style)FindResource("Round"), ToolTip = tip, VerticalAlignment = VerticalAlignment.Center };
        SetIcon(button, icon, filled, color);
        button.Click += (_, _) => click();
        return button;
    }

    private FrameworkElement Row(TodoItem item)
    {
        var background = new SolidColorBrush(Theme.Get("Card"));
        var card = new Border
        {
            Background = background,
            BorderThickness = new Thickness(1.5, 1.5, 1.5, item.Done ? 1.5 : 3),
            CornerRadius = new CornerRadius(14),
            Padding = item.Done ? new Thickness(14, 5, 8, 5) : new Thickness(14, 9, 8, 9),
            MinHeight = item.Done ? 40 : 52,
            Cursor = Cursors.Hand,
            Margin = new Thickness(0, 0, 0, item.Done ? 6 : 8),
        };
        card.SetResourceReference(Border.BorderBrushProperty, "Line");
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        card.Child = grid;

        var check = new CheckBox
        {
            IsChecked = item.Done,
            Style = (Style)FindResource("RoundCheck"),
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false,       // the whole card is the button
        };
        AutomationProperties.SetName(check, item.Text);
        check.Click += (_, _) =>            // only from the keyboard: Tab, then space
        {
            if (_busy) check.IsChecked = item.Done;
            else OnChecked(card, item);
        };

        var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 10, 0) };
        var text = new TextBlock { Text = item.Text, TextWrapping = TextWrapping.Wrap, FontSize = item.Done ? 13.5 : 14.5 };
        text.SetResourceReference(TextBlock.ForegroundProperty, item.Done ? "Muted" : "Ink");
        if (item.Done) text.TextDecorations = TextDecorations.Strikethrough;
        words.Children.Add(text);
        if (!item.Done && item.FocusText() is { Length: > 0 } focused) words.Children.Add(Quiet(focused, new Thickness(0, 2, 0, 0)));

        // On the right: what you need under the mouse, and a star that stays when it is on.
        var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var tools = new List<UIElement>();
        if (item.Done)
        {
            right.Children.Add(Quiet(TodoList.DayText(item.DoneAt ?? DateTime.Now, DateTime.Now), new Thickness(0, 0, 8, 0)));
            var delete = IconButton("M0,0 L9,9 M9,0 L0,9", "Delete", () => Delete(item));
            right.Children.Add(delete);
            tools.Add(delete);
        }
        else
        {
            Button star = IconButton(StarIcon, item.Starred ? "Remove the star" : "Star: keep it on top", () => Star(item), item.Starred, item.Starred ? "EnergyColor" : "Muted");
            Button focus = IconButton(FocusIcon, "Focus on this", () => FocusRequested?.Invoke(item));
            Button? more = null;
            more = IconButton(DotsIcon, "More", () => OpenMenu(more!, false, item), filled: true);
            right.Children.Add(focus);
            right.Children.Add(more);
            right.Children.Add(star);
            tools.Add(focus);
            tools.Add(more);
            if (!item.Starred) tools.Add(star);
            card.MouseRightButtonUp += (_, e) => { e.Handled = true; if (_editing != item.Id) OpenMenu(card, true, item); };
        }
        foreach (UIElement tool in tools)
        {
            tool.Opacity = 0;
            tool.GotKeyboardFocus += (_, _) => tool.BeginAnimation(OpacityProperty, Motion.To(1, 0.15));
            tool.LostKeyboardFocus += (_, _) => { if (!card.IsMouseOver) tool.BeginAnimation(OpacityProperty, Motion.To(0, 0.25)); };
        }

        Grid.SetColumn(words, 1);
        Grid.SetColumn(right, 2);
        grid.Children.Add(check);
        grid.Children.Add(words);
        grid.Children.Add(right);

        // Anywhere on the card: a click checks the task, pressing and moving drags it.
        card.PreviewMouseLeftButtonDown += (_, e) =>
        {
            if (_editing == item.Id || IsInside(e.OriginalSource as DependencyObject, right)) return;
            _pressedId = item.Id;
            _dragStart = e.GetPosition(this);
        };
        card.PreviewMouseMove += (_, e) =>
        {
            if (!item.Done) MaybeStartDrag(card, item, e);
        };
        card.MouseLeftButtonUp += (_, e) =>
        {
            if (_drag is not null) { e.Handled = true; card.ReleaseMouseCapture(); return; }
            if (_pressedId != item.Id) return;   // a drag happened, or the press was on a button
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

        // Hover: the card warms up a little and its buttons appear.
        Color normal = Theme.Get("Card"), hover = Theme.Get("RowHover");
        card.MouseEnter += (_, _) =>
        {
            if (_drag is not null) return;
            background.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(hover, TimeSpan.FromSeconds(0.15)));
            foreach (UIElement tool in tools) tool.BeginAnimation(OpacityProperty, Motion.To(1, 0.15));
        };
        card.MouseLeave += (_, _) =>
        {
            if (_drag?.Item == item) return;
            background.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(normal, TimeSpan.FromSeconds(0.25)));
            foreach (UIElement tool in tools) tool.BeginAnimation(OpacityProperty, Motion.To(0, 0.25));
        };

        return card;
    }

    private TextBlock Quiet(string text, Thickness margin)
    {
        var block = new TextBlock { Text = text, FontSize = 12, Margin = margin, VerticalAlignment = VerticalAlignment.Center };
        block.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        return block;
    }

    private static bool IsInside(DependencyObject? element, DependencyObject container)
    {
        for (; element is not null; element = element is Visual or System.Windows.Media.Media3D.Visual3D
                 ? VisualTreeHelper.GetParent(element) : LogicalTreeHelper.GetParent(element))
            if (element == container) return true;
        return false;
    }

    // ------------------------------------------------------------------ the menu: edit, star, move, delete

    private void OpenMenu(FrameworkElement target, bool atMouse, TodoItem item) => SoftMenu.Show(target, atMouse, new[]
    {
        new MenuChoice("Edit", () => Edit(item)),
        new MenuChoice(item.Starred ? "Remove the star" : "Star", () => Star(item)),
        new MenuChoice("Focus on this", () => FocusRequested?.Invoke(item)),
        new MenuChoice("Move to top", () =>
        {
            _list?.MoveToTop(item.Id);
            _fadeIn.Add(item.Id);
            AfterChange();
        }),
        new MenuChoice("Delete", () => Delete(item), Danger: true),
    });

    private void Star(TodoItem item)
    {
        if (_list is null || _busy) return;
        _list.ToggleStar(item.Id);
        _fadeIn.Add(item.Id);
        RikoSounds.Play(RikoSound.SwitchOn);
        AfterChange();
    }

    /// <summary>The words turn into a text box right there. Enter or a click elsewhere keeps the change, Esc drops it.</summary>
    private void Edit(TodoItem item)
    {
        if (_list is null || _busy || !_rows.TryGetValue(item.Id, out FrameworkElement? row) || ((Border)row).Child is not Grid grid) return;
        StackPanel words = grid.Children.OfType<StackPanel>().First();
        var box = new TextBox { Text = item.Text, FontSize = 14.5, MaxLength = TodoList.MaxLength, BorderThickness = new Thickness(0, 0, 0, 2), Background = Brushes.Transparent, Padding = new Thickness(0, 0, 0, 2), VerticalAlignment = VerticalAlignment.Center };
        box.SetResourceReference(ForegroundProperty, "Ink");
        box.SetResourceReference(TextBox.CaretBrushProperty, "Ink");
        box.SetResourceReference(BorderBrushProperty, "Accent");
        words.Children.Clear();
        words.Children.Add(box);
        _editing = item.Id;

        void Finish(bool keep)
        {
            if (_editing != item.Id) return;
            _editing = null;
            if (keep && _list.Rename(item.Id, box.Text)) AfterChange();
            else Render();
        }
        box.KeyDown += (_, e) =>
        {
            if (e.Key is not (Key.Enter or Key.Escape)) return;
            e.Handled = true;                   // Esc: only the edit, the window stays
            Finish(keep: e.Key == Key.Enter);
        };
        box.LostKeyboardFocus += (_, _) => Finish(keep: true);
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () => { box.Focus(); box.SelectAll(); });
    }

    private void Delete(TodoItem item)
    {
        if (_list is null || _busy || !_rows.TryGetValue(item.Id, out FrameworkElement? row)) return;
        _busy = true;
        Motion.FadeOut(row, 0.18, () =>
        {
            _busy = false;
            TakeOut(i => i.Id == item.Id);
        });
    }

    // ------------------------------------------------------------------ undo

    private void TakeOut(Func<TodoItem, bool> which)
    {
        if (_list is null || _busy) return;
        TodoList.Removed removed = _list.Remove(which);
        RikoSounds.Play(RikoSound.Crumple);
        if (removed.Tasks.Count == 0) return;
        _removed = removed;
        UndoText.Text = removed.Tasks.Count == 1 ? $"Deleted “{removed.Tasks[0].Item.Text}”" : $"Deleted {removed.Tasks.Count} tasks";
        UndoBar.Visibility = Visibility.Visible;
        Motion.FadeIn(UndoBar, fromY: 16, seconds: 0.25);
        _undoTime.Stop();
        _undoTime.Start();
        AfterChange();
    }

    private void Undo()
    {
        if (_list is null || _removed is null) return;
        _list.Restore(_removed);
        foreach (var (_, item) in _removed.Tasks) _fadeIn.Add(item.Id);
        HideUndo();
        AfterChange();
    }

    private void HideUndo()
    {
        _undoTime.Stop();
        _removed = null;
        UndoBar.Visibility = Visibility.Collapsed;
    }

    // ------------------------------------------------------------------ check

    private void OnChecked(FrameworkElement card, TodoItem item)
    {
        if (_list is null || _busy) return;
        bool nowDone = _list.Toggle(item.Id);
        _save?.Invoke();
        RikoSounds.Play(nowDone ? RikoSound.Check : RikoSound.Card);
        if (nowDone && !_list.Open().Any()) Pixels.After(0.3, () => RikoSounds.Play(RikoSound.Success));      // everything is done!
        if (nowDone) TaskCompleted?.Invoke();
        DrawProgress(animate: true);

        // Let the tick pop, then the task fades and moves to its new place.
        _busy = true;
        Pixels.After(nowDone ? 0.42 : 0.15, () => Motion.FadeOut(card, 0.18, () =>
        {
            _busy = false;
            _fadeIn.Add(item.Id);
            Render();
            Changed?.Invoke();
        }));
    }

    // ------------------------------------------------------------------ drag to reorder

    /// <summary>One card in the air. The others slide out of its way.</summary>
    private sealed class Drag
    {
        public required TodoItem Item;
        public required Border Card;
        public required List<(TodoItem Item, FrameworkElement Card, double Top, double Height)> Group;   // where they lie without the drag
        public required int From;
        public required double GrabbedAt;         // the mouse in the list, when it started
        public TranslateTransform Place = new();
        public ScaleTransform Squeeze = new(1, 1);
        public int To;
        public bool Landing;
    }

    private const double Gap = 8;
    private Drag? _drag;

    private void MaybeStartDrag(Border card, TodoItem item, MouseEventArgs e)
    {
        if (_drag is not null) { MoveDrag(); return; }
        if (_list is null || _pressedId != item.Id || e.LeftButton != MouseButtonState.Pressed || _busy) return;
        Vector moved = e.GetPosition(this) - _dragStart;
        if (Math.Abs(moved.Y) < 5 && Math.Abs(moved.X) < 8) return;
        _pressedId = null;

        // Starred and normal tasks stay in their own group.
        var group = _list.Open().Where(i => i.Starred == item.Starred && _rows.ContainsKey(i.Id))
            .Select(i => (i, _rows[i.Id], _rows[i.Id].TranslatePoint(new Point(), ListPanel).Y, _rows[i.Id].ActualHeight)).ToList();
        int from = group.FindIndex(g => g.i == item);
        if (from < 0) return;
        SmoothScroll.Stop(Scroller);
        _drag = new Drag { Item = item, Card = card, Group = group, From = from, To = from, GrabbedAt = _dragStart.Y - ListPanel.TranslatePoint(new Point(), this).Y };
        _busy = true;

        // Picked up: it squeezes a little, turns warm green and floats above the others.
        card.RenderTransformOrigin = new Point(0.5, 0.5);
        card.RenderTransform = new TransformGroup { Children = { _drag.Squeeze, _drag.Place } };
        _drag.Squeeze.BeginAnimation(ScaleTransform.ScaleXProperty, Motion.To(0.97, 0.22, Motion.Springy));
        _drag.Squeeze.BeginAnimation(ScaleTransform.ScaleYProperty, Motion.To(0.94, 0.22, Motion.Springy));
        ((SolidColorBrush)card.Background).BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(Theme.Get("Badge"), TimeSpan.FromSeconds(0.18)));
        card.SetResourceReference(Border.BorderBrushProperty, "Accent");
        card.Cursor = Cursors.SizeNS;
        Panel.SetZIndex(card, 10);
        card.LostMouseCapture += (_, _) => Land();
        card.CaptureMouse();
        CompositionTarget.Rendering += DragFrame;      // smooth, and it scrolls near the edges
        RikoSounds.Play(RikoSound.Cup);
        MoveDrag();
    }

    private void DragFrame(object? sender, EventArgs e)
    {
        if (_drag is null or { Landing: true }) return;
        double y = Mouse.GetPosition(Scroller).Y, edge = 34;
        double push = y < edge ? y - edge : y > Scroller.ViewportHeight - edge ? y - (Scroller.ViewportHeight - edge) : 0;
        if (push != 0 && Scroller.ScrollableHeight > 0) Scroller.ScrollToVerticalOffset(Scroller.VerticalOffset + Math.Clamp(push, -40, 40) * 0.2);
        MoveDrag();
    }

    private void MoveDrag()
    {
        if (_drag is not { Landing: false } drag) return;
        var me = drag.Group[drag.From];
        var last = drag.Group[^1];
        double by = Mouse.GetPosition(ListPanel).Y - drag.GrabbedAt;
        by = Math.Clamp(by, drag.Group[0].Top - me.Top - 14, last.Top + last.Height - me.Top - me.Height + 14);
        drag.Place.Y = by;

        // It takes the place of every card whose middle it has passed.
        double top = me.Top + by, bottom = top + me.Height;
        int to = drag.From;
        while (to > 0 && top < drag.Group[to - 1].Top + drag.Group[to - 1].Height / 2) to--;
        while (to < drag.Group.Count - 1 && bottom > drag.Group[to + 1].Top + drag.Group[to + 1].Height / 2) to++;
        if (to == drag.To) return;
        drag.To = to;
        for (int i = 0; i < drag.Group.Count; i++)
        {
            if (i == drag.From) continue;
            double shift = i > drag.From && i <= to ? -(me.Height + Gap) : i < drag.From && i >= to ? me.Height + Gap : 0;
            if (drag.Group[i].Card.RenderTransform is not TranslateTransform slide || slide.IsFrozen)
                drag.Group[i].Card.RenderTransform = slide = new TranslateTransform();
            slide.BeginAnimation(TranslateTransform.YProperty, Motion.To(shift, 0.2));
        }
    }

    /// <summary>Let go: it glides into its place and gets its normal shape back.</summary>
    private void Land()
    {
        if (_drag is not { Landing: false } drag) return;
        drag.Landing = true;
        RikoSounds.Play(RikoSound.Put);
        CompositionTarget.Rendering -= DragFrame;
        var me = drag.Group[drag.From];
        double way = 0;
        for (int i = drag.From + 1; i <= drag.To; i++) way += drag.Group[i].Height + Gap;
        for (int i = drag.To; i < drag.From; i++) way -= drag.Group[i].Height + Gap;

        drag.Squeeze.BeginAnimation(ScaleTransform.ScaleXProperty, Motion.To(1, 0.2));
        drag.Squeeze.BeginAnimation(ScaleTransform.ScaleYProperty, Motion.To(1, 0.2));
        ((SolidColorBrush)me.Card.GetValue(Border.BackgroundProperty)).BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(Theme.Get("Card"), TimeSpan.FromSeconds(0.2)));
        DoubleAnimation glide = Motion.To(way, 0.2);
        glide.Completed += (_, _) =>
        {
            _drag = null;
            _busy = false;
            if (drag.To != drag.From) _list?.Move(drag.Item.Id, drag.Group[drag.To].Item.Id);
            AfterChange();
        };
        drag.Place.BeginAnimation(TranslateTransform.YProperty, glide);
    }
}
