using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace Riko.App;

/// <summary>Little paper squares that rain over the window once, and clean up after themselves.</summary>
public static class Confetti
{
    private static readonly string[] Colors = { "#EE687A", "#FFD25C", "#68AAE2", "#8FC77E", "#B3A5E0", "#FFB38A" };

    public static void Throw(Canvas over, int count = 90)
    {
        var rng = new Random();
        double w = over.ActualWidth, h = over.ActualHeight;
        if (w < 1 || h < 1) return;
        for (int i = 0; i < count; i++)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(Colors[rng.Next(Colors.Length)]));
            brush.Freeze();
            int size = rng.Next(2) == 0 ? 8 : 6;
            var turn = new RotateTransform(rng.Next(360));
            var piece = new Rectangle { Width = size, Height = size * (rng.Next(2) == 0 ? 1 : 0.6), Fill = brush, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = turn };
            double x = rng.NextDouble() * w, seconds = 2.2 + rng.NextDouble() * 1.8;
            TimeSpan wait = TimeSpan.FromSeconds(rng.NextDouble() * 0.9);
            Canvas.SetLeft(piece, x);
            Canvas.SetTop(piece, -14);
            over.Children.Add(piece);
            var fall = new DoubleAnimation(-14, h + 14, TimeSpan.FromSeconds(seconds)) { BeginTime = wait };
            fall.Completed += (_, _) => over.Children.Remove(piece);
            piece.BeginAnimation(Canvas.TopProperty, fall);
            piece.BeginAnimation(Canvas.LeftProperty, new DoubleAnimation(x, x + rng.Next(-60, 61), TimeSpan.FromSeconds(seconds)) { BeginTime = wait, EasingFunction = Motion.EaseOut });
            turn.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(turn.Angle, turn.Angle + rng.Next(-720, 721), TimeSpan.FromSeconds(seconds)) { BeginTime = wait });
        }
    }
}
