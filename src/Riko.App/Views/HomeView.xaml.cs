using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Riko.Core;

namespace Riko.App;

/// <summary>Home: Riko live, what it's doing, focus quick start and today's open to-dos.</summary>
public partial class HomeView : UserControl
{
    private const int MaxTodos = 5;
    private SpritePlayer? _live;
    private TodoList? _todo;
    private Action? _saveTodo;

    public event Action<FocusPreset>? StartFocusRequested;
    public event Action? SeeAllTodosRequested;

    public HomeView()
    {
        InitializeComponent();
        ShortButton.Click += (_, _) => StartFocusRequested?.Invoke(FocusPreset.Short);
        LongButton.Click += (_, _) => StartFocusRequested?.Invoke(FocusPreset.Long);
        DeepButton.Click += (_, _) => StartFocusRequested?.Invoke(FocusPreset.Deep);
        SeeAllButton.Click += (_, _) => SeeAllTodosRequested?.Invoke();
    }

    public void Attach(TodoList todo, Action saveTodo)
    {
        _todo = todo;
        _saveTodo = saveTodo;
        _live = new SpritePlayer(LiveRiko, SpriteAssets.Manifest, SpriteAssets.LoadSheet);
        _live.Play("idle");
        RenderTodos();
    }

    /// <summary>Called a few times a second while the window is open.</summary>
    public void Refresh(string activity, string animation, string focusStatus)
    {
        ActivityText.Text = activity;
        FocusStatusText.Text = focusStatus;
        if (_live is not null && _live.Has(animation)) _live.Play(animation);
    }

    /// <summary>Stops the live animation while the window is hidden, to save CPU.</summary>
    public void SetRunning(bool running)
    {
        if (_live is null) return;
        if (running) _live.Resume(); else _live.Pause();
    }

    public void RenderTodos()
    {
        if (_todo is null) return;
        TodoPanel.Children.Clear();
        var open = _todo.Ordered().Where(i => !i.Done).Take(MaxTodos).ToList();
        foreach (TodoItem item in open) TodoPanel.Children.Add(Row(item));
        NoTodosText.Visibility = open.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private UIElement Row(TodoItem item)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 5, 0, 5) };
        var check = new CheckBox { Style = (Style)FindResource("RoundCheck"), VerticalAlignment = VerticalAlignment.Center };
        check.Click += (_, _) =>
        {
            _todo!.Toggle(item.Id);
            _saveTodo?.Invoke();
            // Let the tick show for a moment, then the task leaves the list.
            var later = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
            later.Tick += (_, _) => { later.Stop(); RenderTodos(); };
            later.Start();
        };
        var text = new TextBlock
        {
            Text = item.Text,
            Margin = new Thickness(12, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = 380,
            Foreground = (Brush)FindResource("Ink"),
        };
        row.Children.Add(check);
        row.Children.Add(text);
        return row;
    }
}
