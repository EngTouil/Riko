using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Riko.Core;

namespace Riko.App;

/// <summary>Three cards: happy, energy, bored. For Riko on Home and for his friend on Flock.</summary>
public partial class MoodCards : UserControl
{
    private RikoMood? _mood;

    public MoodCards()
    {
        InitializeComponent();
        // Bars need the track width; redraw them (without animation) when it is known or changes.
        HappyTrack.SizeChanged += (_, _) => Draw(animate: false);
        EnergyTrack.SizeChanged += (_, _) => Draw(animate: false);
        BoredTrack.SizeChanged += (_, _) => Draw(animate: false);
    }

    public void Show(RikoMood mood)
    {
        _mood = mood;
        Draw(animate: true);
    }

    private void Draw(bool animate)
    {
        if (_mood is null) return;
        SetBar(HappyBar, HappyTrack, _mood.Happiness, animate);
        SetBar(EnergyBar, EnergyTrack, _mood.Energy, animate);
        SetBar(BoredBar, BoredTrack, _mood.Boredom, animate);
        HappyWord.Text = _mood.HappinessWord;
        EnergyWord.Text = _mood.EnergyWord;
        BoredWord.Text = _mood.BoredomWord;
    }

    internal static void SetBar(FrameworkElement bar, FrameworkElement track, double value, bool animate)
    {
        if (track.ActualWidth <= 0) return;
        double width = Math.Max(10, track.ActualWidth * value / 100);   // never thinner than a dot
        if (animate && bar.Tag is double last && Math.Abs(last - width) < 0.5) return;   // already heading there
        bar.Tag = width;
        Motion.AnimateWidth(bar, width, animate);
    }
}

/// <summary>Five hearts, a word, a thin bar and a note: how close you and Riko are, or Riko and his friend.</summary>
public sealed class HeartsBar : Grid
{
    private const string HeartShape = "M12,21 C5,15 2,12 2,8 A5,5 0 0 1 12,6 A5,5 0 0 1 22,8 C22,12 19,15 12,21 Z";

    private readonly StackPanel _hearts = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _word = new() { FontWeight = FontWeights.SemiBold, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _note = new() { FontSize = 13, Margin = new Thickness(0, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center };
    private readonly Grid _track = new() { Height = 6, Margin = new Thickness(16, 2, 16, 0), VerticalAlignment = VerticalAlignment.Center };
    private readonly Border _bar = new() { CornerRadius = new CornerRadius(3), HorizontalAlignment = HorizontalAlignment.Left };
    private int _shown = -1;
    private double _value;

    public HeartsBar()
    {
        Width = 784;
        ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        ColumnDefinitions.Add(new ColumnDefinition());
        ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var left = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4, 0, 0, 0), Children = { _hearts, _word } };
        var back = new Border { CornerRadius = new CornerRadius(3) };
        back.SetResourceReference(Border.BackgroundProperty, "Soft");
        _bar.SetResourceReference(Border.BackgroundProperty, "HappyColor");
        _word.SetResourceReference(TextBlock.ForegroundProperty, "Ink");
        _note.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        _track.Children.Add(back);
        _track.Children.Add(_bar);
        SetColumn(_track, 1);
        SetColumn(_note, 2);
        Children.Add(left);
        Children.Add(_track);
        Children.Add(_note);
        _track.SizeChanged += (_, _) => MoodCards.SetBar(_bar, _track, _value, animate: false);
    }

    public void Show(int hearts, double value, string word, string note)
    {
        _value = value;
        _word.Text = word;
        _note.Text = note;
        MoodCards.SetBar(_bar, _track, value, animate: true);
        if (hearts == _shown) return;
        bool grew = _shown >= 0 && hearts > _shown;
        _shown = hearts;
        _hearts.Children.Clear();
        for (int i = 0; i < 5; i++)
        {
            var shape = new Path { Data = Geometry.Parse(HeartShape) };
            shape.SetResourceReference(Shape.FillProperty, i < hearts ? "HappyColor" : "ToggleOff");
            var heart = new Viewbox { Width = 16, Height = 16, Margin = new Thickness(1.5, 0, 1.5, 0), Child = shape };
            _hearts.Children.Add(heart);
            if (grew && i == hearts - 1) Motion.FadeIn(heart, fromY: 6, seconds: 0.5);   // the new heart pops in
        }
    }
}
