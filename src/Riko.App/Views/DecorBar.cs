using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Riko.Core;

namespace Riko.App;

/// <summary>A small picture of a thing for the room: as big as it fits, always on whole pixels. Of a wallpaper or a floor you see a piece.</summary>
public static class ThingPicture
{
    /// <param name="most">At most this much bigger than the art.</param>
    public static FrameworkElement Of(Furniture thing, double width, double height, int most, bool lit = false)
    {
        string name = RikoRoom.PictureOf(thing);
        if (lit && thing.Lamp is not null) name = RikoRoom.LampPicture(thing, on: true);
        BitmapSource picture = SpriteAssets.Picture(name + ".png");
        if (thing.Zone == Zone.Curtains)
        {
            // Hanging at a piece of the window.
            var both = new Canvas { Width = 60, Height = 48, ClipToBounds = true, VerticalAlignment = VerticalAlignment.Center };
            foreach (string part in new[] { "room_window", thing.Picture })
            {
                Image piece = Sharp(SpriteAssets.Picture(part + ".png"), 1);
                Canvas.SetLeft(piece, -16);
                both.Children.Add(piece);
            }
            double zoom = most == Pixels.U ? 2 : Math.Min(1.5, height / 48);
            both.LayoutTransform = new ScaleTransform(zoom, zoom);
            return new Grid { Width = 60 * zoom, Height = Math.Max(height, 48 * zoom), Children = { both } };
        }
        if (thing.Zone is Zone.Wallpaper or Zone.Boards)
        {
            int scale = Math.Max(1, most - 1), w = (int)Math.Min(44, width / scale), h = thing.Zone == Zone.Wallpaper ? (int)Math.Min(40, height / scale) : 16;
            picture = new CroppedBitmap(picture, new Int32Rect(90, thing.Zone == Zone.Wallpaper ? 58 - h : 0, w, h));
            picture.Freeze();
            return Framed(Sharp(picture, scale), height);
        }
        int big = Math.Clamp((int)Math.Min(width / picture.PixelWidth, height / picture.PixelHeight), 1, most);
        Image image = Sharp(picture, big);
        if (most == Pixels.U) return image;                  // it stands on the floor of the shop
        return new Grid { Width = width, Height = height, Children = { image } };
    }

    private static Image Sharp(BitmapSource picture, int scale)
    {
        var image = new Image { Source = picture, Width = picture.PixelWidth * scale, Height = picture.PixelHeight * scale, Stretch = Stretch.Fill };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.NearestNeighbor);
        return image;
    }

    private static FrameworkElement Framed(Image image, double height)
    {
        image.Clip = new RectangleGeometry(new Rect(0, 0, image.Width, image.Height), 6, 6);
        return new Grid { Width = image.Width, Height = height, Children = { image } };
    }
}

/// <summary>Under the room while you decorate: what waits in the box, wallpapers, floors, and what to do with the thing you picked.</summary>
public sealed class DecorBar : Grid
{
    private const int PerPage = 8;
    private RikoRoom _room = null!;
    private readonly RadioButton _things, _walls, _floors, _curtains, _bowls;
    private readonly TextBlock _words = Soft.Text("", "Muted", 13);
    private readonly Button _behind, _front, _away, _again;
    private readonly Button _back = Soft.Button("", "Round", () => { }), _next = Soft.Button("", "Round", () => { });
    private readonly UniformGrid _chips = new() { Columns = PerPage, Rows = 1 };
    private readonly TextBlock _empty = Soft.Text("Everything is in the room. New things come from the shop: click your seeds at the top.", "Muted", 13);
    private int _page;
    private string _shown = "";
    private DateTime _noRoomUntil;

    public event Action? Done;

    public DecorBar()
    {
        Width = 784;
        RowDefinitions.Add(new RowDefinition { Height = new GridLength(36) });
        RowDefinitions.Add(new RowDefinition());

        var pill = new Border { CornerRadius = new CornerRadius(16) };
        pill.SetResourceReference(Border.BackgroundProperty, "TabPill");
        var tabs = new UniformGrid { Rows = 1 };
        RadioButton Tab(string name)
        {
            var tab = new RadioButton { GroupName = "Decor", Style = (Style)Application.Current.FindResource("Tab"), Content = name, FontSize = 13 };
            tab.Checked += (_, _) => { _page = 0; _room?.Pick(null); Draw(); };
            tabs.Children.Add(tab);
            return tab;
        }
        _things = Tab("Box");
        _walls = Tab("Walls");
        _floors = Tab("Floors");
        _curtains = Tab("Curtains");
        _bowls = Tab("Bowls");
        var choice = new Border { CornerRadius = new CornerRadius(18), Padding = new Thickness(2), Width = 372, Height = 36, HorizontalAlignment = HorizontalAlignment.Left, Child = new Grid { Children = { pill, tabs } } };
        choice.SetResourceReference(Border.BackgroundProperty, "Soft");
        SlidingTabs.Attach(pill, tabs);

        _behind = Small("Behind", () => _room.MovePicked(front: false));
        _front = Small("In front", () => _room.MovePicked(front: true));
        _away = Small("Put away", () => _room.PutAway());
        _again = Small("Start again", () => { });
        _again.ToolTip = "The room of the first day. What you bought goes into the box.";
        Hold.Attach(_again, "Start again", () => _room.StartAgain());
        Button done = Soft.Button("Done", "Primary", () => Done?.Invoke());
        done.Height = 34;
        done.MinHeight = 0;
        done.FontSize = 13.5;
        done.Margin = new Thickness(8, 0, 0, 0);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Children = { _behind, _front, _away, _again, done } };
        _words.TextWrapping = TextWrapping.NoWrap;
        _words.VerticalAlignment = VerticalAlignment.Center;
        _words.Margin = new Thickness(384, 0, 0, 0);
        Children.Add(new Grid { Children = { choice, _words, buttons } });

        _back.Tag = "M6,0 L0,6 L6,12";
        _next.Tag = "M0,0 L6,6 L0,12";
        AutomationProperties.SetName(_back, "Back");
        AutomationProperties.SetName(_next, "More things");
        _back.Click += (_, _) => { _page--; Draw(); };
        _next.Click += (_, _) => { _page++; Draw(); };
        _back.HorizontalAlignment = HorizontalAlignment.Left;
        _next.HorizontalAlignment = HorizontalAlignment.Right;
        _back.VerticalAlignment = _next.VerticalAlignment = VerticalAlignment.Center;
        _chips.Margin = new Thickness(34, 0, 28, 0);
        _empty.HorizontalAlignment = HorizontalAlignment.Center;
        _empty.VerticalAlignment = VerticalAlignment.Center;
        var strip = new Border { CornerRadius = new CornerRadius(16), BorderThickness = new Thickness(1.5, 1.5, 1.5, 3), Margin = new Thickness(0, 7, 0, 0), Child = new Grid { Children = { _chips, _empty, _back, _next } } };
        strip.SetResourceReference(Border.BackgroundProperty, "Card");
        strip.SetResourceReference(Border.BorderBrushProperty, "Line");
        SetRow(strip, 1);
        Children.Add(strip);
    }

    private static Button Small(string words, Action click)
    {
        Button button = Soft.Button(words, "TagButton", click);
        button.VerticalAlignment = VerticalAlignment.Center;
        button.Margin = new Thickness(6, 0, 0, 0);
        return button;
    }

    public void Attach(RikoRoom room)
    {
        _room = room;
        _things.IsChecked = true;
        room.Rearranged += () => { if (IsVisible) Draw(); };
    }

    /// <param name="thing">Fresh from the shop: straight into the room with it.</param>
    public void Open(string? thing)
    {
        _noRoomUntil = default;
        _page = 0;
        Furniture? fresh = RoomCatalog.Find(thing);
        (fresh?.Zone switch { Zone.Wallpaper => _walls, Zone.Boards => _floors, Zone.Curtains => _curtains, Zone.Bowl => _bowls, _ => _things }).IsChecked = true;
        if (fresh is not null)
        {
            if (RoomPlan.IsPaint(fresh)) _room.Paint(fresh.Id);
            else if (_room.Plan.Where(fresh.Id) is not null) _room.Pick(fresh.Id);
            else TakeOut(fresh);
        }
        Draw();
    }

    private void TakeOut(Furniture thing)
    {
        if (_room.TakeOut(thing.Id)) return;
        _noRoomUntil = DateTime.UtcNow.AddSeconds(4);
        RikoSounds.Play(RikoSound.Nope);
        Draw();
        Pixels.After(4.1, () => { if (IsVisible) Draw(); });
    }

    private void Draw()
    {
        if (_room is null) return;
        Furniture? picked = _room.Picked;
        _words.Text = DateTime.UtcNow < _noRoomUntil ? "No free place!" : picked?.Name ?? (_things.IsChecked == true ? "Drag things where you like." : "Click one to put it up.");
        _words.SetResourceReference(TextBlock.ForegroundProperty, picked is null ? "Muted" : "Ink");
        _behind.Visibility = _front.Visibility = _away.Visibility = picked is null ? Visibility.Collapsed : Visibility.Visible;
        _again.Visibility = picked is null ? Visibility.Visible : Visibility.Collapsed;
        bool may = picked is not null && _room.Plan.CanPutAway(picked.Id);
        _away.IsEnabled = may;
        _away.Opacity = may ? 1 : 0.45;
        _away.ToolTip = may ? null : picked?.Use == RoomUse.Bowl ? "He needs his bowl." : "He needs one perch.";
        ToolTipService.SetShowOnDisabled(_away, true);

        bool box = _things.IsChecked == true;
        Zone paint = _walls.IsChecked == true ? Zone.Wallpaper : _floors.IsChecked == true ? Zone.Boards : _curtains.IsChecked == true ? Zone.Curtains : Zone.Bowl;
        List<Furniture> all = box ? _room.Plan.InBox.ToList() : RoomCatalog.All.Where(f => f.Zone == paint && _room.IsYours(f)).ToList();
        int pages = Math.Max(1, (all.Count + PerPage - 1) / PerPage);
        _page = Math.Clamp(_page, 0, pages - 1);
        _back.Visibility = _page > 0 ? Visibility.Visible : Visibility.Hidden;
        _next.Visibility = _page < pages - 1 ? Visibility.Visible : Visibility.Hidden;
        _empty.Visibility = all.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        string now = box ? "" : _room.Plan.InUse(paint).Id;
        string look = string.Join(',', all.Select(f => f.Id)) + _page + now;
        if (look == _shown) return;
        _shown = look;
        _chips.Children.Clear();
        foreach (Furniture thing in all.Skip(_page * PerPage).Take(PerPage)) _chips.Children.Add(Chip(thing, thing.Id == now));
    }

    private FrameworkElement Chip(Furniture thing, bool inUse)
    {
        FrameworkElement picture = ThingPicture.Of(thing, 78, 50, 3);
        TextBlock name = Soft.Text(thing.Name, inUse ? "Accent" : "Muted", 11);
        name.TextWrapping = TextWrapping.NoWrap;
        name.TextTrimming = TextTrimming.CharacterEllipsis;
        name.HorizontalAlignment = HorizontalAlignment.Center;
        name.Margin = new Thickness(2, 2, 2, 0);
        var hover = new Border { CornerRadius = new CornerRadius(12), Opacity = 0, IsHitTestVisible = false, Margin = new Thickness(1, 3, 1, 3) };
        hover.SetResourceReference(Border.BackgroundProperty, "HoverInk");
        var chip = new Grid
        {
            Background = Brushes.Transparent, Cursor = Cursors.Hand, ToolTip = thing.Sold?.About ?? thing.Name,
            Children = { hover, new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { picture, name } } },
        };
        chip.MouseEnter += (_, _) => hover.BeginAnimation(OpacityProperty, Motion.To(0.06, 0.15));
        chip.MouseLeave += (_, _) => hover.BeginAnimation(OpacityProperty, Motion.To(0, 0.25));
        Point? held = null;
        chip.MouseLeftButtonDown += (_, e) => { held = e.GetPosition(this); chip.CaptureMouse(); e.Handled = true; };
        chip.MouseMove += (_, e) =>
        {
            if (held is not { } from || e.LeftButton != MouseButtonState.Pressed || RoomPlan.IsPaint(thing) || (e.GetPosition(this) - from).Length < 6) return;
            held = null;
            _room.PullOut(thing.Id, e);                    // straight from the box to where you want it
        };
        chip.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            chip.ReleaseMouseCapture();
            if (held is null) return;
            held = null;
            if (!chip.IsMouseOver) return;
            if (RoomPlan.IsPaint(thing)) _room.Paint(thing.Id);
            else TakeOut(thing);
        };
        return chip;
    }
}
