using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using Riko.Core;

namespace Riko.App;

/// <summary>The 3 steps for new users: who you are, how to play with Riko, and what is where. Every step can be skipped.</summary>
public sealed class TourView : Grid
{
    private const int Steps = 3;

    private RikoSettings _settings = new();
    private readonly UIElement[] _cards = new UIElement[Steps];
    private readonly Ellipse[] _dots = new Ellipse[Steps];
    private readonly Button _back, _next;
    private int _step;
    private bool _petted, _carried, _loading;
    private TextBox _name = null!;
    private BirthdayPicker _birthday = null!;
    private Action _sync = () => { };
    private readonly TextBlock _petLine = Todo(), _carryLine = Todo();

    /// <summary>A copy of the settings after every answer.</summary>
    public event Action<RikoSettings>? SettingsChanged;
    /// <summary>The tour is over. True: you went through to the end.</summary>
    public event Action<bool>? Finished;

    public TourView()
    {
        RowDefinitions.Add(new RowDefinition());
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _cards[0] = Hello();
        _cards[1] = Play();
        _cards[2] = Places();
        foreach (UIElement card in _cards) Children.Add(card);

        var skip = Soft.Button("Skip the tour", "TextButton", () => End(false));
        skip.HorizontalAlignment = HorizontalAlignment.Left;
        _back = Soft.Button("Back", "SoftButton", () => Show(_step - 1));
        _next = Soft.Button("Next", "Primary", () => { if (_step == Steps - 1) End(true); else Show(_step + 1); });
        _next.MinWidth = 130;
        _back.Margin = new Thickness(0, 0, 10, 0);
        _back.VerticalAlignment = VerticalAlignment.Center;
        var dots = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        for (int i = 0; i < Steps; i++) dots.Children.Add(_dots[i] = new Ellipse { Width = 9, Height = 9, Margin = new Thickness(5, 0, 5, 0) });
        var foot = new Grid
        {
            Margin = new Thickness(16, 14, 16, 0),
            Children = { skip, dots, new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Children = { _back, _next } } },
        };
        SetRow(foot, 1);
        Children.Add(foot);
    }

    public void Start(RikoSettings settings)
    {
        _settings = settings.Clone();
        _petted = _carried = false;
        ShowProgress();
        _loading = true;
        _sync();
        _loading = false;
        Show(0);
    }

    private void Change(Action<RikoSettings> change)
    {
        if (_loading) return;
        change(_settings);
        SettingsChanged?.Invoke(_settings.Clone());
    }

    private void Show(int step)
    {
        bool forward = step >= _step;
        _step = Math.Clamp(step, 0, Steps - 1);
        for (int i = 0; i < Steps; i++)
        {
            _cards[i].Visibility = i == _step ? Visibility.Visible : Visibility.Collapsed;
            _dots[i].SetResourceReference(Shape.FillProperty, i == _step ? "Accent" : "ToggleOff");
        }
        _back.Visibility = _step == 0 ? Visibility.Collapsed : Visibility.Visible;
        _next.Content = _step == Steps - 1 ? "Let's go!" : "Next";
        Motion.FadeIn(_cards[_step], forward ? 14 : -14, 0.3);
        RikoSounds.Play(RikoSound.Page);
    }

    private void End(bool toTheEnd)
    {
        SaveName();
        Finished?.Invoke(toTheEnd);
    }

    // ------------------------------------------------------------------ 1. hello

    private FrameworkElement Hello()
    {
        var riko = new Image { Source = SpriteAssets.Portrait(), Width = 160, Height = 200, VerticalAlignment = VerticalAlignment.Center, RenderTransform = new TranslateTransform() };
        RenderOptions.SetBitmapScalingMode(riko, BitmapScalingMode.NearestNeighbor);
        riko.IsVisibleChanged += (_, _) => riko.RenderTransform.BeginAnimation(TranslateTransform.YProperty, !riko.IsVisible ? null :
            new DoubleAnimation(0, -6, TimeSpan.FromSeconds(1.3)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } });

        _birthday = new BirthdayPicker();
        _birthday.Picked += (month, day) => Change(s => (s.BirthMonth, s.BirthDay) = (month, day));
        Border name = Soft.Input(out _name, "Your name", 250, Core.Hello.MaxName);
        name.HorizontalAlignment = HorizontalAlignment.Left;
        _name.LostFocus += (_, _) => SaveName();
        _name.KeyDown += (_, e) => { if (e.Key == Key.Enter) SaveName(); };
        _sync += () =>
        {
            _name.Text = _settings.UserName;
            _birthday.Show(_settings.BirthMonth, _settings.BirthDay);
        };

        var words = new StackPanel { Margin = new Thickness(44, 0, 0, 0), Width = 400, VerticalAlignment = VerticalAlignment.Center };
        words.Children.Add(Soft.Text("Hi, I'm Riko!", size: 26, bold: true));
        words.Children.Add(Spaced(Soft.Text("I'm a small bird and I live on your desktop. What's your name?", "Muted", 15), 4, 10));
        words.Children.Add(name);
        words.Children.Add(Spaced(Soft.Text("And when is your birthday? I like cake.", "Muted", 15), 20, 10));
        words.Children.Add(_birthday);
        words.Children.Add(Spaced(Soft.Text("This stays on your PC. I never go online. You can also leave it empty.", "Muted", 12.5), 18, 0));
        return new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Children = { riko, words } };
    }

    private void SaveName()
    {
        string name = Core.Hello.CleanName(_name.Text);
        if (name != _settings.UserName) Change(s => s.UserName = name);
    }

    // ------------------------------------------------------------------ 2. play

    private FrameworkElement Play()
    {
        var bird = new PlayBird(640, 268);
        bird.Petted += () => { _petted = true; ShowProgress(); };
        bird.Carried += () => { _carried = true; ShowProgress(); };
        var stage = new Border { CornerRadius = new CornerRadius(18), Child = bird, HorizontalAlignment = HorizontalAlignment.Center };
        stage.SetResourceReference(Border.BackgroundProperty, "Soft");
        TextBlock title = Soft.Text("Let's play! Try it with me.", size: 22, bold: true);
        title.HorizontalAlignment = HorizontalAlignment.Center;
        var lines = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 12, 0, 0), Children = { _petLine, _carryLine } };
        title.Margin = new Thickness(0, 0, 0, 12);
        return new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { title, stage, lines } };
    }

    private static TextBlock Todo() => new() { FontSize = 14.5, Margin = new Thickness(0, 3, 0, 3) };

    private void ShowProgress()
    {
        Say(_petLine, _petted, "Pet me: rest the mouse on me, then rub gently", "Mmm, that was nice!");
        Say(_carryLine, _carried, "Pick me up: hold the left button and move me around", "Wheee! I always fly back.");
        if (_petted || _carried) RikoSounds.Play(RikoSound.Success);
        // Both done: on to the next step by itself.
        if (_petted && _carried && _step == 1) Pixels.After(1.8, () => { if (_step == 1 && IsVisible) Show(2); });

        static void Say(TextBlock line, bool done, string todo, string thanks)
        {
            line.Text = (done ? "✓  " : "○  ") + (done ? thanks : todo);
            line.SetResourceReference(TextBlock.ForegroundProperty, done ? "Accent" : "Ink");
        }
    }

    // ------------------------------------------------------------------ 3. what is where, and how you like it

    private FrameworkElement Places()
    {
        var places = new StackPanel { Width = 330 };
        places.Children.Add(Soft.Text("What is where", size: 20, bold: true));
        foreach (var (page, line) in new[]
        {
            ("Home", "My room. Give me treats, switch the lamp."),
            ("Focus", "We work together and grow a plant."),
            ("To-do", "Your list. Stars go on top."),
            ("Flock", "My friend and me on our branch."),
            ("Games", "Four games to play with me."),
            ("Settings", "Everything I may and may not do."),
        })
        {
            places.Children.Add(Spaced(Soft.Text(page, size: 14.5, bold: true), 12, 0));
            places.Children.Add(Soft.Text(line, "Muted", 13));
        }
        places.Children.Add(Spaced(Soft.Text("My icon near the clock opens this window. Right-click it for more.", "Muted", 12.5), 16, 0));

        var choices = new StackPanel { Width = 400, Margin = new Thickness(44, 0, 0, 0) };
        choices.Children.Add(Soft.Text("How do you like it?", size: 20, bold: true));
        Pills("I should be", s => s.Temper, (s, v) => s.Temper = v, ("Quiet", Temper.Quiet), ("Normal", Temper.Normal), ("Playful", Temper.Playful));
        Pills("Colors", s => s.DarkMode, (s, v) => { s.DarkMode = v; Theme.Apply(v); }, ("Light", false), ("Cocoa dark", true));
        Pills("Do you want sounds?", s => s.Sounds, (s, v) => { s.Sounds = v; s.EndSound = v; }, ("Yes, soft ones", true), ("No", false));
        Pills("Start with Windows", s => s.StartWithWindows, (s, v) => s.StartWithWindows = v, ("Yes", true), ("No", false));
        Pills("Decorate for Ramadan and Eid", s => s.Ramadan, (s, v) => s.Ramadan = s.Eid = v, ("Yes", true), ("No", false));
        choices.Children.Add(Spaced(Soft.Text("You can change all of this later in Settings.", "Muted", 12.5), 12, 0));
        return new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Children = { places, choices } };

        void Pills<T>(string title, Func<RikoSettings, T> get, Action<RikoSettings, T> set, params (string Text, T Value)[] options) where T : notnull
        {
            choices.Children.Add(Spaced(Soft.Text(title, size: 14.5, bold: true), 10, 6));
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var (text, value) in options)
            {
                var pill = new RadioButton { Content = text, GroupName = "Tour" + title, Style = (Style)Application.Current.FindResource("Pill"), FontSize = 13 };
                pill.Checked += (_, _) => { Change(s => set(s, value)); };
                _sync += () => pill.IsChecked = get(_settings).Equals(value);
                row.Children.Add(pill);
            }
            choices.Children.Add(row);
        }
    }

    private static TextBlock Spaced(TextBlock text, double above, double below)
    {
        text.Margin = new Thickness(0, above, 0, below);
        return text;
    }
}
