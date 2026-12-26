using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Riko.Core;

namespace Riko.App;

/// <summary>Your seeds, at the top of the window. A click opens the small card below.</summary>
public sealed class SeedPurse : Border
{
    private readonly TextBlock _count = Soft.Text("0", size: 14, bold: true);

    public SeedPurse()
    {
        Height = 32;
        CornerRadius = new CornerRadius(16);
        Padding = new Thickness(10, 0, 12, 0);
        Margin = new Thickness(0, 0, 10, 0);
        Cursor = Cursors.Hand;
        ToolTip = "Your seeds";
        SetResourceReference(BackgroundProperty, "Soft");
        _count.VerticalAlignment = VerticalAlignment.Center;
        _count.Margin = new Thickness(7, 0, 0, 0);
        Child = new StackPanel { Orientation = Orientation.Horizontal, Children = { Icon(1.5), _count } };
    }

    public static Image Icon(double size)
    {
        var seed = new Image { Source = SpriteAssets.Picture("seed_coin.png"), Width = 11 * size, Height = 13 * size, VerticalAlignment = VerticalAlignment.Center };
        RenderOptions.SetBitmapScalingMode(seed, BitmapScalingMode.NearestNeighbor);
        return seed;
    }

    public void Show(long seeds)
    {
        string text = Words(seeds);
        if (_count.Text != text) _count.Text = text;
    }

    public static string Words(long seeds) => seeds.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture).Replace(',', ' ');
}

/// <summary>What seeds are, how many you earned today, and a place for a promo code.</summary>
public sealed class SeedCard : Grid
{
    private readonly TextBlock _title = Soft.Text("", size: 18, bold: true), _today = Soft.Text("", "Muted", 12.5), _answer = Soft.Text("", size: 13);
    private readonly TextBox _code;
    private readonly Button _use;
    private readonly Border _bar = new() { Height = 6, CornerRadius = new CornerRadius(3), HorizontalAlignment = HorizontalAlignment.Left };
    private const double Wide = 276;
    private WalletData _wallet = new();
    private bool _checking;

    /// <summary>A code worked: save it, and celebrate.</summary>
    public event Action? Redeemed;

    public SeedCard()
    {
        Background = Brushes.Transparent;                   // a click next to the card closes it
        Visibility = Visibility.Collapsed;
        MouseLeftButtonDown += (_, e) => { Close(); e.Handled = true; };

        TextBlock about = Soft.Text("One seed for every minute Riko is here, also in the background. He is still building his shop: soon you can buy clothes and furniture.", "Muted", 12.5);
        about.Margin = new Thickness(0, 6, 0, 12);
        var track = new Border { Height = 6, CornerRadius = new CornerRadius(3), Child = _bar };
        track.SetResourceReference(Border.BackgroundProperty, "Soft");
        _bar.SetResourceReference(Border.BackgroundProperty, "EnergyColor");
        _today.Margin = new Thickness(0, 5, 0, 16);

        Border box = Soft.Input(out _code, "Got a code?", max: 40);
        _code.CharacterCasing = CharacterCasing.Upper;
        _code.FontSize = 12.5;
        _use = Soft.Button("Use", "SoftButton", Use);
        _use.Margin = new Thickness(8, 0, 0, 0);
        _use.IsEnabled = false;
        _code.TextChanged += (_, _) => { _use.IsEnabled = _code.Text.Trim().Length > 0 && !_checking; _answer.Visibility = Visibility.Collapsed; };
        _code.KeyDown += (_, e) => { if (e.Key == Key.Enter) { Use(); e.Handled = true; } };
        var line = new DockPanel();
        DockPanel.SetDock(_use, Dock.Right);
        line.Children.Add(_use);
        line.Children.Add(box);
        _answer.Margin = new Thickness(2, 8, 0, 0);
        _answer.Visibility = Visibility.Collapsed;

        var head = new StackPanel { Orientation = Orientation.Horizontal, Children = { SeedPurse.Icon(2), _title } };
        _title.Margin = new Thickness(10, 0, 0, 0);
        var card = new Border
        {
            Width = Wide + 40, Padding = new Thickness(18, 16, 18, 18), Margin = new Thickness(0, 62, 20, 0), CornerRadius = new CornerRadius(16), BorderThickness = new Thickness(1.5, 1.5, 1.5, 3),
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
            Child = new StackPanel { Children = { head, about, track, _today, line, _answer } },
        };
        card.SetResourceReference(Border.BackgroundProperty, "Card");
        card.SetResourceReference(Border.BorderBrushProperty, "ToggleOff");
        card.MouseLeftButtonDown += (_, e) => e.Handled = true;
        Children.Add(card);
    }

    public void Attach(WalletData wallet) => _wallet = wallet;

    public void Toggle()
    {
        if (Visibility == Visibility.Visible) { Close(); return; }
        _code.Clear();
        _answer.Visibility = Visibility.Collapsed;
        Refresh();
        Visibility = Visibility.Visible;
        Motion.FadeIn(this, fromY: -8, seconds: 0.2);
    }

    public void Close() => Visibility = Visibility.Collapsed;

    public void Refresh()
    {
        int today = _wallet.Today(Clock.Now);
        _title.Text = SeedPurse.Words(_wallet.Seeds) + (_wallet.Seeds == 1 ? " seed" : " seeds");
        _today.Text = today >= WalletData.PerDay ? $"All {WalletData.PerDay} for today. More tomorrow!" : $"Today: {today} of {WalletData.PerDay}";
        _bar.Width = (Wide + 1) * today / WalletData.PerDay;
    }

    private async void Use()
    {
        string typed = _code.Text;
        if (_checking || typed.Trim().Length == 0) return;
        _checking = true;
        _use.IsEnabled = false;
        string? print = await Task.Run(() => PromoCodes.Fingerprint(typed));       // slow on purpose
        _checking = false;
        CodeResult result = PromoCodes.Use(print, _wallet, out int seeds);
        if (result == CodeResult.Yes) _code.Clear();
        _use.IsEnabled = _code.Text.Trim().Length > 0;
        _answer.Text = result switch
        {
            CodeResult.Yes => $"Yes! {SeedPurse.Words(seeds)} seeds for you.",
            CodeResult.AlreadyUsed => "You already used this one.",
            _ => "Hmm, I don't know this code.",
        };
        _answer.SetResourceReference(TextBlock.ForegroundProperty, result == CodeResult.Yes ? "Accent" : "Danger");
        _answer.Visibility = Visibility.Visible;
        Motion.FadeIn(_answer, 5, 0.2);
        if (result != CodeResult.Yes) return;
        Refresh();
        Redeemed?.Invoke();
    }
}
