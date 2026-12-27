using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Riko.Core;
using Riko.Platform;

namespace Riko.App;

/// <summary>
/// Settings: a small menu on the left, one group of switches at a time. Everything applies right away.
/// On Quiet, the switches it controls are gray; clicking one asks to go back to Normal.
/// </summary>
public partial class SettingsView : UserControl
{
    private const string Repo = "https://github.com/EngTouil/Riko";

    private RikoSettings _settings = new();
    private bool _loading;
    private readonly List<Action> _sync = new();                  // each row: show what the settings say
    private readonly List<(UIElement Row, UIElement Cover)> _quietRows = new();   // what Quiet switches off
    private readonly Dictionary<RadioButton, StackPanel> _groups = new();

    /// <summary>Raised with a copy of the settings after every change.</summary>
    public event Action<RikoSettings>? SettingsChanged;
    /// <summary>You changed something (not while dragging a slider): Riko is happy about it.</summary>
    public event Action? Touched;
    public event Action? TourRequested;
    public event Action<string>? BackupRequested;
    public event Action<IReadOnlyDictionary<string, string>>? RestoreRequested;
    public event Action? ShowRequested;
    public event Action? DizzyRequested;

    /// <summary>The day you two met (for "days together").</summary>
    public DateTime FirstMet { get; set; } = DateTime.Now;

    public SettingsView()
    {
        InitializeComponent();

        BuildRiko(AddGroup("Riko"));
        BuildFun(AddGroup("Fun"));
        BuildYou(AddGroup("You"));
        BuildSounds(AddGroup("Sounds"));
        BuildFocus(AddGroup("Focus"));
        BuildGames(AddGroup("PC games"));
        BuildApp(AddGroup("App"));
        _groups.Keys.First().IsChecked = true;

        SlidingTabs.Attach(TemperPill, TemperPanel);
        foreach (var (choice, temper) in new[] { (QuietChoice, Temper.Quiet), (NormalChoice, Temper.Normal), (PlayfulChoice, Temper.Playful) })
            choice.Checked += (_, _) => Change(s => s.Temper = temper);
        _sync.Add(() =>
        {
            (_settings.Temper switch { Temper.Quiet => QuietChoice, Temper.Playful => PlayfulChoice, _ => NormalChoice }).IsChecked = true;
            TemperLine.Text = _settings.Temper switch
            {
                Temper.Quiet => "Walks a little, no tricks, sounds or talking",
                Temper.Playful => "Always wants to play",
                _ => "Calm, playful after you play with him",
            };
            bool quiet = _settings.Temper == Temper.Quiet;
            foreach (var (row, cover) in _quietRows)
            {
                row.IsEnabled = !quiet;
                row.Opacity = quiet ? 0.45 : 1;
                cover.Visibility = quiet ? Visibility.Visible : Visibility.Collapsed;
            }
            if (!quiet && _askedAboutQuiet) CloseAsk();
        });

        AskNo.Click += (_, _) => CloseAsk();
        AskYes.Click += (_, _) =>
        {
            Action? yes = _onYes;
            CloseAsk();
            yes?.Invoke();
        };
    }

    public void Load(RikoSettings settings)
    {
        _settings = settings.Clone();
        SyncAll();
    }

    private void SyncAll()
    {
        _loading = true;
        foreach (Action sync in _sync) sync();
        _loading = false;
    }

    /// <summary>Every switch, choice and slider ends up here.</summary>
    private void Change(Action<RikoSettings> change, bool touched = true)
    {
        if (_loading) return;
        change(_settings);
        SyncAll();
        SettingsChanged?.Invoke(_settings.Clone());
        if (!touched) return;
        Touched?.Invoke();
    }

    // ------------------------------------------------------------------ the groups

    private void BuildRiko(StackPanel page)
    {
        StackPanel card = Card(page);
        Switch(card, "Fly around", "Visits your windows and watches your cursor", "He also comes to sit on this window when you open it. Off: Riko stays where he is until you move him.",
               s => s.Wandering, (s, on) => s.Wandering = on);
        Choice(card, "Where he can go", "Your windows too, or only the taskbar", "On \"Taskbar only\" he never sits on your windows. The friend follows him.",
               new[] { ("Everywhere", false), ("Taskbar only", true) }, s => s.TaskbarOnly, (s, v) => s.TaskbarOnly = v);
        ScreenChoice(card);
        Switch(card, "Hide in fullscreen", "When a window fills your screen", "Off: he also sits on top of your big windows and fullscreen videos. For the games he knows he always hides; add your own under PC games.",
               s => s.HideInFullscreen, (s, on) => s.HideInFullscreen = on);
        Switch(card, "Nap when you're away", "Falls asleep when you don't use the PC", "He only knows how long the mouse and keyboard were not used, never what you typed.",
               s => s.IdleSleep, (s, on) => s.IdleSleep = on);
        Choice(card, "Nap after", "Quiet minutes before he sleeps", null,
               RikoSettings.NapChoices.Select(m => ($"{m} min", m)).ToArray(), s => s.NapMinutes, (s, v) => s.NapMinutes = v, s => s.IdleSleep);
        Switch(card, "Night mode", "Nightcap on, slower and calmer", null, s => s.NightMode, (s, on) => s.NightMode = on);
        Hours(card);
        Switch(card, "React to your PC", "Tired when it works hard, sleepy on low battery", "He reads how busy the processor is and the battery level, nothing else.",
               s => s.PcReactions, (s, on) => s.PcReactions = on, last: true);
    }

    private void BuildFun(StackPanel page)
    {
        StackPanel card = Card(page);
        Switch(card, "Dance to music", "Dances when music plays", "He only sees how loud the speakers are. Nothing is recorded.",
               s => s.MusicReaction, (s, on) => s.MusicReaction = on);
        Switch(card, "Little surprises", "Letters, small gifts and rare moments", "About twice a week something waits on the floor of his room. Off: nothing new comes, but your letters and treasures stay.",
               s => s.Surprises, (s, on) => s.Surprises = on);
        Switch(card, "Little tricks", "Peekaboo, staring and tapping", "He peeks from the edge of the screen, stares at your cursor and taps on the glass. Silent.",
               s => s.Playful, (s, on) => s.Playful = on, quiet: true);
        Switch(card, "Cursor thief", "Borrows your cursor when you step away", "Only when your desktop is in front, never over an app or a game. Move the mouse and he gives it back.",
               s => s.CursorThief, (s, on) => s.CursorThief = on, quiet: true);
        Switch(card, "Ride your cursor", "Hops on your resting cursor", "Only once you're good friends. Move fast and he flies off.",
               s => s.RideCursor, (s, on) => s.RideCursor = on, quiet: true);
        Switch(card, "Invites you to play", "Asks for a game when he is bored, once a day at most", null,
               s => s.GameInvites, (s, on) => s.GameInvites = on, quiet: true);
        Switch(card, "Quotes", "Shares a thought when you're back on the desktop", null,
               s => s.Quotes, (s, on) => s.Quotes = on, quiet: true);
        Choice(card, "How often", "How often he shares a thought", null,
               new[] { ("Rarely", HowOften.Rarely), ("Sometimes", HowOften.Sometimes), ("Often", HowOften.Often) },
               s => s.QuotesHowOften, (s, v) => s.QuotesHowOften = v, s => s.Quotes, quiet: true, last: true);
    }

    private void BuildSounds(StackPanel page)
    {
        StackPanel card = Card(page);
        Switch(card, "Song when you click him", "Sings his little song", "Click without dragging. He sings with every note, and stops if you pick him up.",
               s => s.ClickSound, (s, on) => s.ClickSound = on, quiet: true);
        Volume(card, "Song volume", s => s.SongVolume, (s, v) => s.SongVolume = v, s => s.ClickSound, RikoSounds.PreviewSong);
        Switch(card, "Sounds", "Soft little sounds for Riko and this window", "Riko is quiet while you focus; only what you press answers. Silent during games and presentations. On the desktop you mostly hear him when you play with him.",
               s => s.Sounds, (s, on) => s.Sounds = on, quiet: true);
        Volume(card, "Sound volume", s => s.Volume, (s, v) => s.Volume = v, s => s.Sounds || s.EndSound == true,
               RikoSounds.Preview);
        Switch(card, "Room sounds", "Rain, the fireplace and the fish tank, very quiet", "Only while you look at his room, and only when Sounds is on.",
               s => s.RoomSounds, (s, on) => s.RoomSounds = on, quiet: true, last: true);
    }

    private void BuildFocus(StackPanel page)
    {
        StackPanel card = Card(page);
        Switch(card, "Break reminders", "Riko stretches next to your cursor, so you stretch too", "He counts the minutes you really use the PC. A real break starts the count again.",
               s => s.BreakReminder, (s, on) => s.BreakReminder = on);
        Choice(card, "Remind me after", "Minutes of work", null, RikoSettings.BreakChoices.Select(m => ($"{m} min", m)).ToArray(),
               s => s.BreakMinutes, (s, v) => s.BreakMinutes = v, s => s.BreakReminder);
        Switch(card, "Sound at the end", "A small music box when a focus session ends", "It uses the sound volume, and works even when the sounds are off.",
               s => s.EndSound == true, (s, on) => s.EndSound = on, quiet: true, last: true);
    }

    // ------------------------------------------------------------------ you: name, birthday, holidays

    private void BuildYou(StackPanel page)
    {
        StackPanel card = Card(page);
        Border box = Soft.Input(out TextBox name, "Your name", 220, Hello.MaxName);
        void Save()
        {
            string clean = Hello.CleanName(name.Text);
            if (clean != _settings.UserName) Change(s => s.UserName = clean);
        }
        name.LostFocus += (_, _) => Save();
        name.KeyDown += (_, e) => { if (e.Key == Key.Enter) Save(); };
        _sync.Add(() => { if (!name.IsKeyboardFocusWithin) name.Text = _settings.UserName; });
        AddRow(card, Row(Label("Your name", "Riko uses it now and then", "It stays on this PC, like everything else."), box), quiet: false, last: false);

        var birthday = new BirthdayPicker();
        birthday.Picked += (month, day) =>
        {
            if ((month, day) != (_settings.BirthMonth, _settings.BirthDay)) Change(s => (s.BirthMonth, s.BirthDay) = (month, day));
        };
        _sync.Add(() => birthday.Show(_settings.BirthMonth, _settings.BirthDay));
        AddRow(card, Row(Label("Your birthday", "Cake, party hats and confetti", "Only the day and the month. Riko has a birthday too: the day you two met."), birthday), quiet: false, last: true);

        StackPanel days = Card(page, "Holidays", "Riko decorates his room and the branch.");
        Switch(days, "New Year", "Fireworks at his window", null, s => s.NewYear, (s, on) => s.NewYear = on);
        Switch(days, "Ramadan", "Lanterns, all month", null, s => s.Ramadan, (s, on) => s.Ramadan = on);
        Switch(days, "Eid al-Fitr and Eid al-Adha", "Lanterns and sweets", null, s => s.Eid, (s, on) => s.Eid = on);

        Button less = MakeButton("−", "TagButton"), more = MakeButton("+", "TagButton");
        less.Margin = more.Margin = new Thickness(0);
        AutomationProperties.SetName(less, "One day earlier");
        AutomationProperties.SetName(more, "One day later");
        TextBlock shift = Text("", "Ink", 13.5);
        shift.Width = 104;
        shift.TextAlignment = TextAlignment.Center;
        shift.VerticalAlignment = VerticalAlignment.Center;
        less.Click += (_, _) => Change(s => s.MoonShift = Math.Max(-Holidays.MaxShift, s.MoonShift - 1));
        more.Click += (_, _) => Change(s => s.MoonShift = Math.Min(Holidays.MaxShift, s.MoonShift + 1));
        TextBlock next = Text("", "Muted", 12.5);
        next.Margin = new Thickness(14, 0, 14, 10);
        var stepper = new StackPanel { Orientation = Orientation.Horizontal, Children = { less, shift, more } };
        _sync.Add(() =>
        {
            int by = _settings.MoonShift, days = Math.Abs(by);
            shift.Text = by == 0 ? "As calculated" : $"{days} day{(days == 1 ? "" : "s")} {(by > 0 ? "later" : "earlier")}";
            stepper.IsEnabled = _settings.Ramadan || _settings.Eid;
            stepper.Opacity = stepper.IsEnabled ? 1 : 0.45;
            next.Text = !stepper.IsEnabled ? "" : $"Next: Ramadan {When(Holiday.Ramadan)}, Eid al-Fitr {When(Holiday.EidFitr)}, Eid al-Adha {When(Holiday.EidAdha)}";
            string When(Holiday holiday) => Holidays.Next(holiday, Clock.Now, by) is { } day ? day.ToString("d MMM yyyy", System.Globalization.CultureInfo.InvariantCulture) : "?";
        });
        AddRow(days, Row(Label("Moon sighting", "Move Ramadan and Eid by a day", "Riko calculates the dates without the internet. In your country the moon may be seen a day earlier or later."), stepper), quiet: false, last: true);
        days.Children.Add(next);
    }

    // ------------------------------------------------------------------ games

    private void BuildGames(StackPanel page)
    {
        StackPanel card = Card(page);
        Switch(card, "Close Riko when a game starts", "The safest choice for games with an anti-cheat",
               "Riko quits completely instead of hiding. Open him again when you're done playing.",
               s => s.CloseForGames, (s, on) => s.CloseForGames = on, last: true);

        StackPanel mine = Card(page, "Your games", "Riko hides and does nothing while one of these runs.");
        var tags = new WrapPanel { Margin = new Thickness(14, 4, 14, 0) };
        mine.Children.Add(tags);

        // Type a name, or pick from the programs that are open.
        Border box = Soft.Input(out TextBox input, "Type a game, like Minecraft.exe");
        Button add = MakeButton("Add", "SoftButton"), pick = MakeButton("Pick from open programs", "SoftButton");
        add.Margin = pick.Margin = new Thickness(8, 0, 0, 0);
        var line = new DockPanel { Margin = new Thickness(14, 4, 14, 12) };
        DockPanel.SetDock(pick, Dock.Right);
        DockPanel.SetDock(add, Dock.Right);
        line.Children.Add(pick);
        line.Children.Add(add);
        line.Children.Add(box);
        mine.Children.Add(line);

        TextBlock pickHint = Text("", "Muted", 12.5);
        pickHint.Margin = new Thickness(14, 0, 14, 6);
        pickHint.Visibility = Visibility.Collapsed;
        var open = new WrapPanel { Margin = new Thickness(14, 0, 14, 8) };
        mine.Children.Add(pickHint);
        mine.Children.Add(open);

        void AddGames(string text)
        {
            var all = GameRules.ParseList(_settings.MyGames).ToList();
            foreach (string name in GameRules.ParseList(text))
                if (!all.Contains(name, StringComparer.OrdinalIgnoreCase)) all.Add(name);
            Change(s => s.MyGames = string.Join(", ", all));
        }
        void AddTyped()
        {
            if (input.Text.Trim().Length == 0) return;
            AddGames(input.Text);
            input.Clear();
        }
        add.Click += (_, _) => AddTyped();
        input.KeyDown += (_, e) => { if (e.Key == Key.Enter) AddTyped(); };
        pick.Click += (_, _) =>
        {
            open.Children.Clear();
            var already = GameRules.ParseList(_settings.MyGames);
            foreach (string name in RunningPrograms.WithWindows())
            {
                if (already.Contains(name, StringComparer.OrdinalIgnoreCase) || GameRules.KnownGame(name) is not null) continue;
                Button one = MakeButton("+  " + name, "TagButton");
                one.Click += (_, _) => { open.Children.Remove(one); AddGames(name); };
                open.Children.Add(one);
            }
            pickHint.Text = open.Children.Count > 0 ? "Click your game to add it:" : "Nothing to pick. Start your game once, then try again.";
            pickHint.Visibility = Visibility.Visible;
        };
        string shown = "?";
        _sync.Add(() =>
        {
            if (shown == _settings.MyGames) return;      // nothing changed here: leave the tags alone
            shown = _settings.MyGames;
            tags.Children.Clear();
            foreach (string name in GameRules.ParseList(_settings.MyGames))
            {
                Button tag = MakeButton(name + "   ×", "TagButton");
                tag.ToolTip = "Remove";
                tag.Click += (_, _) => Change(s => s.MyGames = string.Join(", ", GameRules.ParseList(s.MyGames).Where(g => g != name)));
                tags.Children.Add(tag);
            }
            tags.Visibility = tags.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        });

        StackPanel known = Card(page, "Already known", "He always hides for these, and for any game with these anti-cheats.");
        var names = new WrapPanel { Margin = new Thickness(14, 4, 14, 8) };
        foreach (string name in GameRules.KnownGames.Values.Concat(GameRules.AntiCheats.Values).Distinct())
        {
            var tag = new Border { CornerRadius = new CornerRadius(12), Padding = new Thickness(11, 4, 11, 5), Margin = new Thickness(0, 0, 6, 6), Child = Text(name, "Muted", 12.5) };
            tag.SetResourceReference(Border.BackgroundProperty, "Soft");
            names.Children.Add(tag);
        }
        known.Children.Add(names);
    }

    // ------------------------------------------------------------------ app, backup, about

    private readonly List<DateTime> _darkFlips = new();
    private int _versionClicks;

    private void BuildApp(StackPanel page)
    {
        StackPanel card = Card(page);
        Switch(card, "Start with Windows", "Riko wakes up with your PC", "No admin rights needed.", s => s.StartWithWindows, (s, on) => s.StartWithWindows = on);
        Switch(card, "Dark mode", "Cocoa colors for this window", null, s => s.DarkMode, (s, on) =>
        {
            s.DarkMode = on;
            Pixels.After(0.22, () => Theme.Apply(on));       // the switch arrives first, then the colors fade
            DateTime now = DateTime.UtcNow;
            _darkFlips.RemoveAll(t => now - t > TimeSpan.FromSeconds(12));
            _darkFlips.Add(now);
            if (_darkFlips.Count < 5) return;
            _darkFlips.Clear();
            DizzyRequested?.Invoke();
        }, last: true);

        StackPanel data = Card(page, "Back up my Riko", "Tasks, moods, the friend and settings in one file. Handy for a new PC.");
        Button save = MakeButton("Save a copy", "SoftButton"), restore = MakeButton("Restore", "SoftButton");
        restore.Margin = new Thickness(8, 0, 0, 0);
        data.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(14, 6, 14, 12), Children = { save, restore } });
        save.Click += (_, _) =>
        {
            var dialog = new Microsoft.Win32.SaveFileDialog { FileName = $"My Riko {DateTime.Now:yyyy-MM-dd}", DefaultExt = ".riko", Filter = "Riko backup|*.riko" };
            if (dialog.ShowDialog(Window.GetWindow(this)) == true) BackupRequested?.Invoke(dialog.FileName);
        };
        restore.Click += (_, _) =>
        {
            var dialog = new Microsoft.Win32.OpenFileDialog { Filter = "Riko backup|*.riko" };
            if (dialog.ShowDialog(Window.GetWindow(this)) != true) return;
            if (!Backup.TryRead(dialog.FileName, out var files))
            {
                Say("That file isn't a Riko backup, so nothing was changed.");
                return;
            }
            Ask("Replace everything here with that backup? Riko restarts after.", "Restore", () => RestoreRequested?.Invoke(files), "Cancel");
        };

        BuildAbout(Card(page));

        Button reset = MakeButton("Reset settings to default", "SoftButton");
        reset.HorizontalAlignment = HorizontalAlignment.Left;
        reset.Margin = new Thickness(0, 2, 0, 6);
        reset.Click += (_, _) => Ask("Put every setting back to how it was at the start? Your name, birthday, holidays and own games stay.", "Reset", () =>
        {
            RikoSettings fresh = _settings.Reset();
            Change(_ => _settings = fresh);
            Theme.Apply(fresh.DarkMode);
        }, "Cancel");
        Button tour = MakeButton("Show the tour again", "SoftButton");
        tour.Margin = new Thickness(8, 2, 0, 6);
        tour.Click += (_, _) => TourRequested?.Invoke();
        page.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Children = { reset, tour } });
    }

    private void BuildAbout(StackPanel card)
    {
        Version? v = typeof(SettingsView).Assembly.GetName().Version;
        var portrait = new Image { Source = SpriteAssets.Portrait(), Width = 40, Height = 50, VerticalAlignment = VerticalAlignment.Center };
        RenderOptions.SetBitmapScalingMode(portrait, BitmapScalingMode.NearestNeighbor);
        TextBlock version = Text(v is null ? "Riko" : $"Riko {v.Major}.{v.Minor}.{v.Build}", "Ink", 15);
        version.FontWeight = FontWeights.SemiBold;
        version.MouseLeftButtonDown += (_, _) =>
        {
            if (++_versionClicks < 7) return;
            _versionClicks = 0;
            ShowRequested?.Invoke();
        };
        TextBlock days = Text("", "Muted", 12.5), made = Text("Made with love by Mohammed Touil", "Muted", 12.5);
        TextBlock dedication = Text("For my girlfriend, and for the first Riko, the little bird she misses.", "Muted", 12.5);
        TextBlock license = Text("Free and open source (GPL-3.0). Riko never goes online.", "Muted", 12.5);
        IsVisibleChanged += (_, _) =>
        {
            int together = Math.Max(1, (DateTime.Today - FirstMet.Date).Days + 1);
            days.Text = together == 1 ? "Your first day together" : $"{together} days together";
        };
        var about = new StackPanel { Margin = new Thickness(16, 0, 0, 0), Children = { version, days, made, dedication, license } };
        card.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(14, 12, 14, 4), Children = { portrait, about } });

        Button news = MakeButton("What's new", "TagButton"), updates = MakeButton("Check for updates", "TagButton"), github = MakeButton("GitHub", "TagButton"), feedback = MakeButton("Send feedback", "TagButton");
        feedback.ToolTip = "Opens GitHub in your browser. You need a free account there to write";
        updates.ToolTip = "Opens the download page in your browser";
        card.Children.Add(new WrapPanel { Margin = new Thickness(14, 8, 14, 6), Children = { news, updates, github, feedback } });
        updates.Click += (_, _) => OpenInBrowser(Repo + "/releases/latest");
        github.Click += (_, _) => OpenInBrowser(Repo);
        feedback.Click += (_, _) => OpenInBrowser(Repo + "/issues/new");

        var list = new StackPanel { Margin = new Thickness(14, 0, 14, 10), Visibility = Visibility.Collapsed };
        card.Children.Add(list);
        news.Click += (_, _) =>
        {
            if (list.Children.Count == 0)
            {
                var (title, points) = Changelog.Latest(ReadChangelog());
                TextBlock head = Text(title, "Ink", 13.5);
                head.FontWeight = FontWeights.SemiBold;
                list.Children.Add(head);
                foreach (string point in points)
                {
                    TextBlock line = Text("•  " + point, "Muted", 12.5);
                    line.Margin = new Thickness(0, 4, 0, 0);
                    list.Children.Add(line);
                }
            }
            bool show = list.Visibility != Visibility.Visible;
            list.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            if (show) Motion.FadeIn(list, 8, 0.25);
        };
    }

    private static string ReadChangelog()
    {
        var info = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/CHANGELOG.md"));
        if (info is null) return "";
        using var reader = new StreamReader(info.Stream);
        return reader.ReadToEnd();
    }

    /// <summary>Your browser opens the page, only when you click. Riko itself never connects to anything.</summary>
    private static void OpenInBrowser(string url)
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (System.ComponentModel.Win32Exception)
        {
            // No browser set up: nothing to do.
        }
    }

    // ------------------------------------------------------------------ questions

    private Action? _onYes;
    private bool _askedAboutQuiet;

    private void Ask(string question, string yes, Action onYes, string no)
    {
        _askedAboutQuiet = false;
        _onYes = onYes;
        AskText.Text = question;
        AskYes.Content = yes;
        AskYes.Visibility = Visibility.Visible;
        AskNo.Content = no;
        AskBox.Visibility = Visibility.Visible;
        Motion.FadeIn(AskBox, 16, 0.28);
    }

    private void Say(string text)
    {
        Ask(text, "", () => { }, "OK");
        AskYes.Visibility = Visibility.Collapsed;
    }

    private void CloseAsk()
    {
        _onYes = null;
        _askedAboutQuiet = false;
        AskBox.Visibility = Visibility.Collapsed;
    }

    private void AskAboutQuiet()
    {
        Ask("Riko is on Quiet, so this is off. Switch to Normal?", "Switch to Normal", () => Change(s => s.Temper = Temper.Normal), "Stay on Quiet");
        _askedAboutQuiet = true;
    }

    // ------------------------------------------------------------------ building blocks

    private StackPanel AddGroup(string name)
    {
        var page = new StackPanel { Visibility = Visibility.Collapsed };
        Pages.Children.Add(page);
        var item = new RadioButton { Content = name, GroupName = "SettingsMenu", Style = (Style)FindResource("MenuItemText") };
        item.Checked += (_, _) =>
        {
            CloseAsk();
            foreach (var (other, panel) in _groups) panel.Visibility = other == item ? Visibility.Visible : Visibility.Collapsed;
            SmoothScroll.Stop(Scroller);
            Scroller.ScrollToTop();
            if (!IsVisible) return;
            Motion.FadeIn(page, 10, 0.26);
        };
        MenuPanel.Children.Add(item);
        _groups[item] = page;
        return page;
    }

    private StackPanel Card(StackPanel page, string? title = null, string? line = null)
    {
        var inside = new StackPanel();
        if (title is not null)
        {
            TextBlock head = Text(title, "Ink", 14);
            head.FontWeight = FontWeights.SemiBold;
            head.Margin = new Thickness(14, 10, 14, 0);
            inside.Children.Add(head);
        }
        if (line is not null)
        {
            TextBlock below = Text(line, "Muted", 12.5);
            below.Margin = new Thickness(14, 2, 14, 6);
            inside.Children.Add(below);
        }
        page.Children.Add(new Border { Style = (Style)FindResource("CardBox"), Padding = new Thickness(4), Margin = new Thickness(0, 0, 0, 12), Child = inside });
        return inside;
    }

    private static TextBlock Text(string text, string color, double size)
    {
        var block = new TextBlock { Text = text, FontSize = size, TextWrapping = TextWrapping.Wrap };
        block.SetResourceReference(TextBlock.ForegroundProperty, color);
        return block;
    }

    private Button MakeButton(string text, string style) =>
        new() { Content = text, Style = (Style)FindResource(style), FontSize = style == "TagButton" ? 12.5 : 13 };

    /// <summary>The name, one short line, and a "?" with the rest.</summary>
    private static StackPanel Label(string title, string line, string? help)
    {
        var head = new StackPanel { Orientation = Orientation.Horizontal, Children = { Text(title, "Ink", 14) } };
        if (help is not null)
        {
            TextBlock mark = Text("?", "Muted", 10.5);
            mark.FontWeight = FontWeights.Bold;
            mark.HorizontalAlignment = HorizontalAlignment.Center;
            mark.VerticalAlignment = VerticalAlignment.Center;
            var circle = new Border { Width = 16, Height = 16, CornerRadius = new CornerRadius(8), Margin = new Thickness(7, 1, 0, 0), Child = mark, ToolTip = help, Cursor = Cursors.Help };
            circle.SetResourceReference(Border.BackgroundProperty, "Soft");
            ToolTipService.SetInitialShowDelay(circle, 120);
            ToolTipService.SetShowDuration(circle, 20000);
            head.Children.Add(circle);
        }
        TextBlock below = Text(line, "Muted", 12.5);
        below.Margin = new Thickness(0, 2, 0, 0);
        return new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { head, below } };
    }

    private void AddRow(StackPanel card, UIElement row, bool quiet, bool last)
    {
        if (quiet)
        {
            // On Quiet, this sheet lies over the gray switch and answers your click.
            var cover = new Border { Background = Brushes.Transparent, Cursor = Cursors.Hand, Visibility = Visibility.Collapsed };
            cover.MouseLeftButtonUp += (_, _) => AskAboutQuiet();
            _quietRows.Add((row, cover));
            card.Children.Add(new Grid { Children = { row, cover } });
        }
        else
        {
            card.Children.Add(row);
        }
        if (!last) card.Children.Add(new System.Windows.Shapes.Rectangle { Style = (Style)FindResource("Divider") });
    }

    private void Switch(StackPanel card, string title, string line, string? help, Func<RikoSettings, bool> get, Action<RikoSettings, bool> set,
                        bool quiet = false, bool last = false)
    {
        var box = new CheckBox { Style = (Style)FindResource("Toggle"), Content = Label(title, line, help) };
        AutomationProperties.SetName(box, title);
        AutomationProperties.SetHelpText(box, line);
        box.Checked += (_, _) => Change(s => set(s, true));
        box.Unchecked += (_, _) => Change(s => set(s, false));
        _sync.Add(() => box.IsChecked = get(_settings));
        AddRow(card, box, quiet, last);
    }

    /// <summary>A row with a label on the left and something on the right.</summary>
    private static Grid Row(UIElement label, FrameworkElement right)
    {
        var row = new Grid { Margin = new Thickness(14, 9, 14, 9), MinHeight = 34 };
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(right, 1);
        right.VerticalAlignment = VerticalAlignment.Center;
        row.Children.Add(label);
        row.Children.Add(right);
        return row;
    }

    private void Choice<T>(StackPanel card, string title, string line, string? help, (string Text, T Value)[] options,
                           Func<RikoSettings, T> get, Action<RikoSettings, T> set, Func<RikoSettings, bool>? enabled = null,
                           bool quiet = false, bool last = false) where T : notnull
    {
        var pills = new StackPanel { Orientation = Orientation.Horizontal };
        string group = "Choice" + title;
        foreach (var (text, value) in options)
        {
            var pill = new RadioButton { Content = text, GroupName = group, Style = (Style)FindResource("Pill"), FontSize = 13, Margin = new Thickness(6, 0, 0, 0) };
            pill.Checked += (_, _) => Change(s => set(s, value));
            AutomationProperties.SetName(pill, $"{title}: {text}");
            _sync.Add(() => pill.IsChecked = get(_settings).Equals(value));
            pills.Children.Add(pill);
        }
        if (enabled is not null) _sync.Add(() => { pills.IsEnabled = enabled(_settings); });
        AddRow(card, Row(Label(title, line, help), pills), quiet, last);
    }

    /// <summary>Only there when you have more than one screen. It looks again each time you open the page.</summary>
    private void ScreenChoice(StackPanel card)
    {
        var place = new StackPanel();
        card.Children.Add(place);
        (string Text, string Value)[] shown = [];
        void Look()
        {
            var now = Screens.Choices(DesktopSensors.AllScreens());
            if (now.SequenceEqual(shown)) return;
            shown = now;
            place.Children.Clear();
            if (now.Length < 2) return;
            var pills = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var (text, value) in now)
            {
                var pill = new RadioButton { Content = text, GroupName = "ChoiceScreen", Style = (Style)FindResource("Pill"), FontSize = 13, Margin = new Thickness(6, 0, 0, 0), Tag = value };
                AutomationProperties.SetName(pill, "His screen: " + text);
                pill.Checked += (_, _) => Change(s => s.Screen = value);
                pills.Children.Add(pill);
            }
            AddRow(place, Row(Label("His screen", "Where Riko and his friend live", "If you unplug that screen, he waits on the main one. A fullscreen game or video hides him on every screen."), pills), quiet: false, last: false);
        }
        void Mark()
        {
            foreach (RadioButton pill in place.Children.OfType<Grid>().SelectMany(row => row.Children.OfType<StackPanel>()).SelectMany(p => p.Children.OfType<RadioButton>()))
                pill.IsChecked = (string)pill.Tag == (shown.Any(s => s.Value == _settings.Screen) ? _settings.Screen : "");
        }
        _sync.Add(() => { Look(); Mark(); });
        IsVisibleChanged += (_, _) => { if (IsVisible) SyncAll(); };
    }

    private void Volume(StackPanel card, string title, Func<RikoSettings, int> get, Action<RikoSettings, int> set, Func<RikoSettings, bool> enabled,
                        Action preview, bool last = false)
    {
        var slider = new Slider { Minimum = 0, Maximum = 100, Width = 220, Style = (Style)FindResource("SoftSlider"), IsMoveToPointEnabled = true };
        AutomationProperties.SetName(slider, title);
        TextBlock number = Text("", "Muted", 13);
        number.Width = 42;
        number.TextAlignment = TextAlignment.Right;
        number.VerticalAlignment = VerticalAlignment.Center;
        slider.ValueChanged += (_, _) => Change(s => set(s, (int)Math.Round(slider.Value)), touched: false);
        slider.PreviewMouseLeftButtonUp += (_, _) => preview();     // let go: hear it
        var right = new StackPanel { Orientation = Orientation.Horizontal, Children = { slider, number } };
        _sync.Add(() =>
        {
            if ((int)Math.Round(slider.Value) != get(_settings)) slider.Value = get(_settings);
            number.Text = $"{get(_settings)}%";
            right.IsEnabled = enabled(_settings);
            right.Opacity = right.IsEnabled ? 1 : 0.45;
        });
        TextBlock name = Text(title, "Ink", 14);
        name.VerticalAlignment = VerticalAlignment.Center;
        AddRow(card, Row(name, right), quiet: true, last);
    }

    private void Hours(StackPanel card)
    {
        FrameworkElement Stepper(string what, Func<RikoSettings, int> get, Action<RikoSettings, int> set)
        {
            Button less = MakeButton("−", "TagButton"), more = MakeButton("+", "TagButton");
            less.Margin = more.Margin = new Thickness(0);
            AutomationProperties.SetName(less, what + ", one hour earlier");
            AutomationProperties.SetName(more, what + ", one hour later");
            TextBlock hour = Text("", "Ink", 14);
            hour.Width = 52;
            hour.TextAlignment = TextAlignment.Center;
            hour.VerticalAlignment = VerticalAlignment.Center;
            less.Click += (_, _) => Change(s => set(s, (get(s) + 23) % 24));
            more.Click += (_, _) => Change(s => set(s, (get(s) + 1) % 24));
            _sync.Add(() => hour.Text = $"{get(_settings):00}:00");
            return new StackPanel { Orientation = Orientation.Horizontal, Children = { less, hour, more } };
        }
        TextBlock to = Text("to", "Muted", 13);
        to.Margin = new Thickness(12, 0, 12, 0);
        to.VerticalAlignment = VerticalAlignment.Center;
        var right = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Children = { Stepper("Night starts", s => s.NightFrom, (s, h) => s.NightFrom = h), to, Stepper("Night ends", s => s.NightTo, (s, h) => s.NightTo = h) },
        };
        _sync.Add(() =>
        {
            right.IsEnabled = _settings.NightMode;
            right.Opacity = right.IsEnabled ? 1 : 0.45;
        });
        AddRow(card, Row(Label("Night hours", "When his night starts and ends", null), right), quiet: false, last: false);
    }
}
