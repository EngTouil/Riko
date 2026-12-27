using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Riko.Core;

namespace Riko.App;

/// <summary>
/// The record player from close up, in the middle of the room: three records to choose from, how loud, and stop.
/// A click next to it closes it; the music goes on.
/// </summary>
internal sealed class RecordPanel : Grid
{
    private readonly Border _card;
    private readonly List<Choice> _choices = new();
    private readonly TextBlock _line = Soft.Text("", "Muted", 12.5), _percent = Soft.Text("", "Muted", 12.5);
    private readonly Slider _slider;
    private readonly Button _stop;
    private readonly DispatcherTimer _turning = new() { Interval = TimeSpan.FromMilliseconds(110) };
    private Action<int> _loud = _ => { };
    private bool _filling;
    private int _frame;

    /// <summary>You put another record on.</summary>
    public event Action? Chosen;

    public RecordPanel()
    {
        Visibility = Visibility.Collapsed;
        var shade = new Border { Background = new SolidColorBrush(Color.FromArgb(0x70, 0x1A, 0x14, 0x12)) };
        shade.MouseLeftButtonDown += (_, e) => { e.Handled = true; RikoSounds.Play(RikoSound.Close); Close(); };
        Children.Add(shade);

        TextBlock title = Soft.Text("Record player", size: 16, bold: true);
        Button close = Soft.Button("", "Round", () => { RikoSounds.Play(RikoSound.Close); Close(); });
        close.ToolTip = "Close. The music goes on.";
        close.HorizontalAlignment = HorizontalAlignment.Right;
        close.VerticalAlignment = VerticalAlignment.Top;
        close.Margin = new Thickness(0, -4, -8, 0);
        var head = new Grid { Height = 44, Children = { new StackPanel { Children = { title, _line } }, close } };

        var row = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, Margin = new Thickness(-5, 5, -5, 9) };
        foreach (MusicRecord record in RecordPlayer.All)
        {
            var choice = new Choice(record, () => Pick(record));
            _choices.Add(choice);
            row.Children.Add(choice);
        }

        _slider = new Slider { Minimum = 0, Maximum = 100, Style = (Style)Application.Current.FindResource("SoftSlider"), IsMoveToPointEnabled = true, VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(_slider, "Volume");
        _slider.ValueChanged += (_, _) =>
        {
            _percent.Text = $"{Math.Round(_slider.Value)}%";
            if (!_filling) _loud((int)Math.Round(_slider.Value));
        };
        TextBlock volume = Soft.Text("Volume", size: 13);
        volume.VerticalAlignment = _percent.VerticalAlignment = VerticalAlignment.Center;
        volume.Margin = new Thickness(0, 0, 12, 0);
        _percent.Width = 38;
        _percent.TextAlignment = TextAlignment.Right;
        _stop = Soft.Button("Stop", "TagButton", () => { RecordPlayer.Stop(); RikoSounds.Play(RikoSound.Needle); Draw(); });
        _stop.Margin = new Thickness(12, 0, 0, 0);
        _stop.VerticalAlignment = VerticalAlignment.Center;
        var foot = new DockPanel { Height = 30 };
        DockPanel.SetDock(volume, Dock.Left);
        DockPanel.SetDock(_stop, Dock.Right);
        DockPanel.SetDock(_percent, Dock.Right);
        foreach (UIElement part in new UIElement[] { volume, _stop, _percent, _slider }) foot.Children.Add(part);

        _card = new Border
        {
            Width = 420, CornerRadius = new CornerRadius(18), BorderThickness = new Thickness(1.5, 1.5, 1.5, 3), Padding = new Thickness(20, 14, 20, 12),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Child = new StackPanel { Children = { head, row, foot } },
        };
        _card.SetResourceReference(Border.BackgroundProperty, "Card");
        _card.SetResourceReference(Border.BorderBrushProperty, "Line");
        _card.MouseLeftButtonDown += (_, e) => e.Handled = true;
        Children.Add(_card);
        _turning.Tick += (_, _) =>
        {
            _frame++;
            Draw();
        };
    }

    public bool IsOpen => Visibility == Visibility.Visible;

    /// <param name="percent">How loud it is now.</param>
    /// <param name="loud">You moved the slider.</param>
    public void Open(int percent, Action<int> loud)
    {
        _loud = loud;
        _filling = true;
        _slider.Value = percent;
        _filling = false;
        Draw();
        _turning.Start();
        Visibility = Visibility.Visible;
        BeginAnimation(OpacityProperty, null);
        Opacity = 0;
        BeginAnimation(OpacityProperty, Motion.To(1, 0.18));
        Motion.FadeIn(_card, 10, 0.25);
    }

    public void Close()
    {
        if (!IsOpen) return;
        _turning.Stop();
        Visibility = Visibility.Collapsed;
    }

    /// <summary>The one that plays: a click stops it. Another one: it takes over.</summary>
    private void Pick(MusicRecord record)
    {
        RikoSounds.Play(RikoSound.Needle);
        if (RecordPlayer.Now == record) RecordPlayer.Stop();
        else
        {
            RecordPlayer.Play(record);
            Chosen?.Invoke();
        }
        Draw();
    }

    private void Draw()
    {
        _line.Text = RecordPlayer.Now is { } now ? $"{now.Name} is playing" : "Choose a record";
        _stop.IsEnabled = RecordPlayer.IsPlaying;
        _stop.Opacity = RecordPlayer.IsPlaying ? 1 : 0.45;
        foreach (Choice choice in _choices) choice.Draw(_frame);
    }

    private sealed class Choice : Border
    {
        private readonly MusicRecord _record;
        private readonly Image _disc = new() { Width = 78, Height = 78, Stretch = Stretch.Fill };
        private readonly TextBlock _about;
        private readonly Border _hover = new() { CornerRadius = new CornerRadius(13), Opacity = 0, IsHitTestVisible = false };
        private int _turn;

        public Choice(MusicRecord record, Action click)
        {
            _record = record;
            Margin = new Thickness(5, 0, 5, 0);
            Padding = new Thickness(0, 10, 0, 8);
            CornerRadius = new CornerRadius(14);
            BorderThickness = new Thickness(1.5);
            Cursor = Cursors.Hand;
            SetResourceReference(BackgroundProperty, "Soft");
            RenderOptions.SetBitmapScalingMode(_disc, BitmapScalingMode.NearestNeighbor);
            TextBlock name = Soft.Text(record.Name, size: 13.5, bold: true);
            _about = Soft.Text(record.About, "Muted", 11.5);
            name.HorizontalAlignment = _about.HorizontalAlignment = HorizontalAlignment.Center;
            name.Margin = new Thickness(0, 7, 0, 1);
            _hover.SetResourceReference(BackgroundProperty, "HoverInk");
            _hover.Margin = new Thickness(0, -10, 0, -8);
            Child = new Grid { Children = { new StackPanel { Children = { _disc, name, _about } }, _hover } };
            MouseEnter += (_, _) => _hover.BeginAnimation(OpacityProperty, Motion.To(0.05, 0.15));
            MouseLeave += (_, _) => _hover.BeginAnimation(OpacityProperty, Motion.To(0, 0.25));
            MouseLeftButtonUp += (_, e) => { e.Handled = true; click(); };
        }

        /// <summary>Only the record that plays turns.</summary>
        public void Draw(int frame)
        {
            bool plays = RecordPlayer.Now == _record;
            if (plays) _turn = frame % 4;
            _disc.Source = SpriteAssets.Picture($"f_record_{_record.Id}{_turn}.png");
            _about.Text = plays ? "♪ playing" : _record.About;
            _about.SetResourceReference(TextBlock.ForegroundProperty, plays ? "Accent" : "Muted");
            SetResourceReference(BorderBrushProperty, plays ? "Accent" : "Soft");
        }
    }
}
