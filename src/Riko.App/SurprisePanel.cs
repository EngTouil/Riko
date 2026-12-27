using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Riko.Core;

namespace Riko.App;

/// <summary>
/// A letter, a gift or the treasure chest from close up, in the middle of the page. A click next to it closes it.
/// </summary>
internal sealed class SurprisePanel : Grid
{
    private readonly Border _card = new()
    {
        CornerRadius = new CornerRadius(18), BorderThickness = new Thickness(1.5, 1.5, 1.5, 3), Padding = new Thickness(24, 16, 24, 16),
        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
    };
    private Action? _closed;

    public SurprisePanel()
    {
        Visibility = Visibility.Collapsed;
        var shade = new Border { Background = new SolidColorBrush(Color.FromArgb(0x70, 0x1A, 0x14, 0x12)), CornerRadius = new CornerRadius(20) };
        shade.MouseLeftButtonDown += (_, e) => { e.Handled = true; RikoSounds.Play(RikoSound.Close); Close(); };
        Children.Add(shade);
        _card.SetResourceReference(Border.BackgroundProperty, "Card");
        _card.SetResourceReference(Border.BorderBrushProperty, "Line");
        _card.MouseLeftButtonDown += (_, e) => e.Handled = true;
        Children.Add(_card);
    }

    public bool IsOpen => Visibility == Visibility.Visible;

    private void Open(double width, UIElement content, Action? closed)
    {
        _closed = closed;
        _card.Width = width;
        _card.Child = content;
        if (IsOpen) return;
        Visibility = Visibility.Visible;
        BeginAnimation(OpacityProperty, null);
        Opacity = 0;
        BeginAnimation(OpacityProperty, Motion.To(1, 0.18));
        Motion.FadeIn(_card, 10, 0.25);
    }

    public void Close()
    {
        if (!IsOpen) return;
        Visibility = Visibility.Collapsed;
        _card.Child = null;
        Action? closed = _closed;
        _closed = null;
        closed?.Invoke();
    }

    private static string Date(DateTime day) => day.ToString("d MMM yyyy", CultureInfo.InvariantCulture);

    private Button CloseButton()
    {
        Button close = Soft.Button("", "Round", () => { RikoSounds.Play(RikoSound.Close); Close(); });
        close.ToolTip = "Close";
        close.HorizontalAlignment = HorizontalAlignment.Right;
        close.VerticalAlignment = VerticalAlignment.Top;
        close.Margin = new Thickness(0, -6, -12, 0);
        return close;
    }

    // ------------------------------------------------------------------ letters

    /// <summary>One letter, or all of them with arrows: then it starts with this one.</summary>
    /// <param name="friend">The name of Riko's friend.</param>
    public void ShowLetters(IReadOnlyList<Kept> letters, int at, string friend, Action? closed = null)
    {
        Kept kept = letters[at];
        Letter letter = Letters.Find(kept.Id)!;
        TextBlock title = Soft.Text(letter.Title, size: 17, bold: true), words = Soft.Text(letter.Words(friend), size: 14.5);
        title.Margin = new Thickness(0, 0, 26, 8);
        words.LineHeight = 22;
        words.MinHeight = 88;                     // so the arrows stay in place from letter to letter
        TextBlock name = Soft.Text(letter.ByFriend ? friend : "Riko", size: 15, bold: true), day = Soft.Text(Date(kept.Day), "Muted", 12.5);
        name.FontStyle = FontStyles.Italic;
        name.HorizontalAlignment = HorizontalAlignment.Right;
        name.VerticalAlignment = VerticalAlignment.Center;
        day.VerticalAlignment = VerticalAlignment.Center;
        var foot = new Grid { Margin = new Thickness(0, 12, 0, 0), MinHeight = 30, Children = { name } };
        if (letters.Count == 1) foot.Children.Add(day);
        else
        {
            Button older = Arrow("M6,0 L0,6 L6,12", at - 1, "Older"), newer = Arrow("M0,0 L6,6 L0,12", at + 1, "Newer");
            TextBlock count = Soft.Text($"{at + 1} of {letters.Count}", size: 12.5);
            count.VerticalAlignment = VerticalAlignment.Center;
            count.TextAlignment = TextAlignment.Center;
            count.MinWidth = 52;
            day.Margin = new Thickness(12, 0, 0, 0);
            foot.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(-8, 0, 0, 0), Children = { older, count, newer, day } });
        }
        Open(452, new Grid { Children = { new StackPanel { Children = { title, words, foot } }, CloseButton() } }, closed);

        Button Arrow(string shape, int to, string tip)
        {
            Button arrow = Soft.Button("", "Round", () => { RikoSounds.Play(RikoSound.Page); ShowLetters(letters, to, friend, closed); });
            arrow.Tag = shape;
            arrow.ToolTip = tip;
            arrow.IsEnabled = to >= 0 && to < letters.Count;
            arrow.Opacity = arrow.IsEnabled ? 1 : 0.3;
            return arrow;
        }
    }

    // ------------------------------------------------------------------ gifts

    /// <param name="scale">How many times bigger than drawn.</param>
    public void ShowGift(string picture, int scale, string title, string words, string button, Action? closed)
    {
        TextBlock name = Soft.Text(title, size: 17, bold: true), about = Soft.Text(words, "Muted", 13.5);
        name.TextAlignment = about.TextAlignment = TextAlignment.Center;
        name.Margin = new Thickness(0, 14, 0, 3);
        Button yes = Soft.Button(button, "SoftButton", Close);
        yes.HorizontalAlignment = HorizontalAlignment.Center;
        yes.Margin = new Thickness(0, 16, 0, 2);
        Image image = Big(picture, scale);
        image.Margin = new Thickness(0, 8, 0, 0);
        Open(330, new Grid { Children = { new StackPanel { Children = { image, name, about, yes } }, CloseButton() } }, closed);
        Motion.FadeIn(image, 18, 0.5);
    }

    private static Image Big(string name, int scale)
    {
        var picture = SpriteAssets.Picture(name + ".png");
        var image = new Image { Source = picture, Width = picture.PixelWidth * scale, Height = picture.PixelHeight * scale, Stretch = Stretch.Fill, HorizontalAlignment = HorizontalAlignment.Center };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.NearestNeighbor);
        return image;
    }

    // ------------------------------------------------------------------ the treasure chest

    public void ShowTreasures(SurpriseData data, Action? closed = null)
    {
        TextBlock title = Soft.Text("Riko's treasures", size: 17, bold: true);
        const string hint = "Point at one to hear its story.";
        string count = data.Treasures.Count == Treasures.All.Count ? "All twelve! He can't believe it either." : $"{data.Treasures.Count} of {Treasures.All.Count} found";
        TextBlock name = Soft.Text(count, size: 14, bold: true), about = Soft.Text(hint, "Muted", 13);
        name.TextAlignment = about.TextAlignment = TextAlignment.Center;
        name.Margin = new Thickness(0, 10, 0, 1);
        var grid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 6, Margin = new Thickness(-4, 10, -4, 0) };
        foreach (Treasure treasure in Treasures.All)
        {
            Kept? kept = data.Treasures.Find(t => t.Id == treasure.Id);
            var box = new Border { CornerRadius = new CornerRadius(12), Margin = new Thickness(4), Height = 58, Child = Big("t_" + treasure.Id + (kept is null ? "_dark" : ""), 5) };
            ((Image)box.Child).VerticalAlignment = VerticalAlignment.Center;
            box.SetResourceReference(Border.BackgroundProperty, "Soft");
            if (kept is null) box.Child.Opacity = 0.35;
            box.MouseEnter += (_, _) =>
            {
                name.Text = kept is null ? "Not found yet" : treasure.Name;
                about.Text = kept is null ? "He is still looking." : $"{treasure.About}  ·  {Date(kept.Day)}";
            };
            grid.Children.Add(box);
        }
        grid.MouseLeave += (_, _) => (name.Text, about.Text) = (count, hint);
        Open(470, new Grid { Children = { new StackPanel { Children = { title, grid, name, about } }, CloseButton() } }, closed);
    }
}
