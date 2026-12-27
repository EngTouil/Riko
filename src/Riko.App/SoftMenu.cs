using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Riko.Core;

namespace Riko.App;

/// <summary>One line of a <see cref="SoftMenu"/>. Off = shown gray. Hold = keep it pressed until it is full.</summary>
public sealed record MenuChoice(string Text, Action Do, bool Danger = false, bool On = true, bool Hold = false);

/// <summary>
/// The small menu behind "..." and a right-click. Pressing anywhere else closes it, and does only that:
/// closing a menu never checks a task by accident.
/// </summary>
public static class SoftMenu
{
    private static Popup? _open;

    public static bool IsOpen => _open is not null;

    public static void Close()
    {
        if (_open is not { } popup) return;
        _open = null;
        popup.IsOpen = false;
    }

    /// <param name="atMouse">At the cursor (right-click), or below the target.</param>
    public static void Show(FrameworkElement target, bool atMouse, IEnumerable<MenuChoice> choices, int columns = 1)
    {
        Close();
        if (Window.GetWindow(target) is not { } window) return;
        Watch(window);

        Panel lines = columns > 1 ? new UniformGrid { Columns = columns } : new StackPanel();
        foreach (MenuChoice choice in choices) lines.Children.Add(Line(choice));
        var box = new Border
        {
            Child = lines,
            Padding = new Thickness(6),
            CornerRadius = new CornerRadius(14),
            BorderThickness = new Thickness(1.5, 1.5, 1.5, 3),
            MinWidth = 160,
        };
        box.SetResourceReference(Border.BackgroundProperty, "Card");
        box.SetResourceReference(Border.BorderBrushProperty, "ToggleOff");
        _open = new Popup
        {
            Child = box,
            PlacementTarget = target,
            AllowsTransparency = true,
            PopupAnimation = PopupAnimation.Fade,
            StaysOpen = true,
            Placement = atMouse ? PlacementMode.MousePoint : PlacementMode.Custom,
            CustomPopupPlacementCallback = (menu, below, _) => new[]
            {
                new CustomPopupPlacement(new Point(below.Width - menu.Width, below.Height + 4), PopupPrimaryAxis.Vertical),    // right edges line up
                new CustomPopupPlacement(new Point(below.Width - menu.Width, -menu.Height - 4), PopupPrimaryAxis.Vertical),
            },
        };
        _open.IsOpen = true;
    }

    private static FrameworkElement Line(MenuChoice choice)
    {
        var words = new TextBlock { Text = choice.Text, FontSize = 13.5 };
        words.SetResourceReference(TextBlock.ForegroundProperty, choice.Danger ? "Danger" : "Ink");
        var line = new Border { Child = words, Padding = new Thickness(12, 7, 16, 7), CornerRadius = new CornerRadius(9), Background = Brushes.Transparent, Cursor = Cursors.Hand };
        if (!choice.On)
        {
            line.Opacity = 0.4;
            line.IsHitTestVisible = false;
            return line;
        }
        line.MouseEnter += (_, _) => line.SetResourceReference(Border.BackgroundProperty, "Soft");
        line.MouseLeave += (_, _) => line.Background = Brushes.Transparent;
        if (choice.Hold)
        {
            var fill = new SoftShape { Opacity = 0.45, Margin = new Thickness(-12, -7, -16, -7) };
            fill.SetResourceReference(SoftShape.FillProperty, "Danger");
            line.Child = null;                          // the words move into the grid
            line.Child = new Grid { Children = { fill, words } };
            Action? release = null;
            void LetGo() { release?.Invoke(); release = null; }
            line.MouseLeftButtonDown += (_, e) =>
            {
                e.Handled = true;
                release = StartHold(fill, choice);
            };
            line.MouseLeftButtonUp += (_, e) => { e.Handled = true; LetGo(); };
            line.MouseLeave += (_, _) => LetGo();
            return line;
        }
        line.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            RikoSounds.Play(RikoSound.Click);
            Close();
            choice.Do();
        };
        return line;
    }

    private static Action StartHold(SoftShape fill, MenuChoice choice) => Riko.App.Hold.Start(fill, 9, () =>
    {
        Close();
        choice.Do();
    });

    private static Window? _watched;

    private static void Watch(Window window)
    {
        if (_watched == window) return;
        _watched = window;
        window.PreviewMouseDown += (_, e) =>
        {
            if (_open is null || _open.Child.IsMouseOver) return;      // presses inside the menu pass through here too
            Close();
            e.Handled = true;
        };
        window.PreviewMouseWheel += (_, _) => Close();
        window.PreviewKeyDown += (_, e) =>
        {
            if (_open is null) return;
            Close();
            e.Handled = e.Key == Key.Escape;       // Esc closes the menu, not the window
        };
        window.Deactivated += (_, _) => { if (_open?.Child.IsMouseOver != true) Close(); };
        window.IsVisibleChanged += (_, _) => Close();
    }
}
