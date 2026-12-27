using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace Riko.Core.Tests;

/// <summary>Looks at the window's own files: with only the keyboard you must see where you are, and every button needs a name for screen readers.</summary>
public class KeyboardTests
{
    private static string App([CallerFilePath] string here = "") => Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "src", "Riko.App");

    private static IEnumerable<(string Name, string Text)> Files(string pattern) =>
        Directory.GetFiles(App(), pattern, SearchOption.AllDirectories)
                 .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
                 .Select(f => (Path.GetFileName(f), File.ReadAllText(f)));

    [Fact]
    public void NobodyHidesTheKeyboardRing()
    {
        foreach (var (name, text) in Files("*.xaml").Concat(Files("*.cs")))
            Assert.False(Regex.IsMatch(text, @"FocusVisualStyle""\s+Value=""\{x:Null\}|FocusVisualStyle\s*=\s*(""\{x:Null\}""|null)"), name);
    }

    [Fact]
    public void EveryStyleOfAButton_HasTheRing()
    {
        string theme = Files("Theme.xaml").Single().Text;
        var styles = Regex.Matches(theme, @"<Style x:Key=""(\w+)"" TargetType=""(Button|CheckBox|RadioButton|Slider)""(.*?)</Style>", RegexOptions.Singleline);
        Assert.True(styles.Count >= 11);
        foreach (Match style in styles)
            Assert.True(style.Groups[3].Value.Contains("StaticResource KeyRing") || style.Groups[3].Value.StartsWith(" BasedOn"), style.Groups[1].Value);
    }

    /// <summary>With the mouse you never see it.</summary>
    [Fact]
    public void TheRing_HasNoColor_UntilYouUseTheKeyboard()
    {
        Assert.Equal(2, Regex.Count(Files("Theme.xaml").Single().Text, @"Stroke=""\{DynamicResource KeyRingColor\}"""));
        Assert.Contains("KeyRing.Listen();", Files("App.xaml.cs").Single().Text);
    }

    /// <summary>A round button only has a picture. Its name comes from the tooltip, or it gets one by hand.</summary>
    [Fact]
    public void EveryPictureButton_HasAName()
    {
        int seen = 0;
        foreach (var (name, text) in Files("*.cs"))
            foreach (Match button in Regex.Matches(text, @"(\w+) = Soft\.Button\("""", ""Round"""))
            {
                string it = Regex.Escape(button.Groups[1].Value);
                Assert.True(Regex.IsMatch(text, $@"\b{it}\.ToolTip = |SetName\({it}, "), $"{name}: {button.Groups[1].Value}");
                seen++;
            }
        foreach (var (name, text) in Files("*.xaml"))
            foreach (Match button in Regex.Matches(text, @"<Button [^>]*StaticResource Round(Minimize)?\}[^>]*>"))
            {
                Assert.True(button.Value.Contains("ToolTip=") || button.Value.Contains("AutomationProperties.Name="), $"{name}: {button.Value}");
                seen++;
            }
        Assert.True(seen >= 9, $"only {seen} found");
    }

    [Fact]
    public void EverySliderAndTextBox_HasAName()
    {
        foreach (var (name, text) in Files("*.xaml"))
            foreach (Match box in Regex.Matches(text, @"<(TextBox|Slider) [^>]*>"))
                Assert.True(box.Value.Contains("AutomationProperties.Name="), $"{name}: {box.Value}");
        foreach (var (name, text) in Files("*.cs"))
            foreach (Match slider in Regex.Matches(text, @"(\w+) = new Slider\b"))
                Assert.True(Regex.IsMatch(text, $@"SetName\({slider.Groups[1].Value}, "), $"{name}: {slider.Groups[1].Value}");
    }
}
