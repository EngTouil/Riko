using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Riko.App;

/// <summary>Buttons that ask once before they do something you can't take back.</summary>
public static class TwoStep
{
    /// <summary>
    /// First click: the button turns red and asks. A second click within 3 seconds runs
    /// <paramref name="action"/>; otherwise the button calms down again.
    /// </summary>
    public static void Attach(Button button, string label, Action action, string question = "Sure? Click again")
    {
        Style normal = button.Style;
        var danger = (Style)Application.Current.FindResource("DangerButton");
        var timeout = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };

        void Calm()
        {
            timeout.Stop();
            button.Style = normal;
            button.Content = label;
        }

        timeout.Tick += (_, _) => Calm();
        button.Click += (_, _) =>
        {
            if (timeout.IsEnabled)
            {
                Calm();
                action();
                return;
            }
            button.Style = danger;
            button.Content = question;
            Motion.FadeIn(button, fromY: 0, seconds: 0.2);
            timeout.Start();
        };
        button.IsVisibleChanged += (_, _) => Calm();   // leaving the page cancels the question
    }
}
