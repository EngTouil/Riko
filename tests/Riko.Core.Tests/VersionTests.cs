using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Riko.Core;

namespace Riko.Core.Tests;

/// <summary>A new version is written down in four files.</summary>
public class VersionTests
{
    private static string Read(string file, [CallerFilePath] string here = "") => File.ReadAllText(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", file));

    [Fact]
    public void EveryFile_HasTheSameVersion()
    {
        string version = Regex.Match(Read("src/Riko.App/Riko.App.csproj"), "<Version>(.+?)</Version>").Groups[1].Value;
        Assert.Matches(@"^\d+\.\d+\.\d+$", version);
        Assert.Contains($"#define AppVersion \"{version}\"", Read("installer/Riko.iss"));
        Assert.All(Regex.Matches(Read("publish.bat"), @"RikoSetup-([\d.]+)\.exe").Select(m => m.Groups[1].Value), found => Assert.Equal(version, found));
        Assert.StartsWith(version + ":", Changelog.Latest(Read("CHANGELOG.md")).Title);
    }
}

/// <summary>Files exactly as 1.8.0 wrote them. After the update everything must still be there.</summary>
public sealed class UpdateTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "riko-update-" + Guid.NewGuid());
    public UpdateTests() => Directory.CreateDirectory(_folder);
    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private string Old(string name, string text)
    {
        string path = Path.Combine(_folder, name);
        File.WriteAllText(path, text);
        return path;
    }

    [Fact]
    public void Seeds_Tasks_Plants_Room_Scores_AndSettings_Survive()
    {
        var wallet = new WalletStore(Old("seeds.json", """{"Seeds":8421,"Day":"2026-12-27T00:00:00","EarnedToday":77,"UsedCodes":["f1","f2"],"Owned":["beanie","f_fire"],"RikoWears":"beanie","FriendWears":"","RikoFeathers":"","FriendFeathers":""}"""));
        var todo = new TodoStore(Old("todo.json", """{"Items":[{"Id":"5d7c841d-2a9a-4c16-89a3-f065e8e34f40","Text":"TP6 مراجعة","Done":false,"Starred":true,"CreatedAt":"2026-12-22T18:51:12","DoneAt":null,"FocusMinutes":75}]}"""));
        var garden = new GardenStore(Old("garden.json", """{"Plants":[{"Id":"5d7c841d-2a9a-4c16-89a3-f065e8e34f41","Kind":5,"Size":2,"PlantedAt":"2026-12-26T10:00:00","Minutes":90,"Task":"TP6","Gift":false}],"Waiting":[],"Day":"2026-12-27T00:00:00","MinutesToday":50,"SessionsToday":2}"""));
        var games = new GamesStore(Old("games.json", """{"Level":"Hard","Rival":"Riko","Scores":{"Hands-Riko":{"You":5,"Rival":3}},"FewestTries":{"Extreme":15},"CupStreak":1,"CupBest":4}"""));
        var settings = new SettingsStore(Old("settings.json", """{"FirstRunDone":true,"Temper":"Playful","SoundVolume":35,"Sounds":true,"DarkMode":true,"MyGames":"cs2.exe","UserName":"Sam","BirthMonth":3,"BirthDay":4}"""));

        WalletData w = wallet.Load();
        Assert.Equal((8421L, 77, "beanie", 2), (w.Seeds, w.EarnedToday, w.RikoWears, w.UsedCodes.Count));
        TodoItem task = Assert.Single(todo.Load().Items);
        Assert.Equal(("TP6 مراجعة", 75, true), (task.Text, task.FocusMinutes, task.Starred));
        GardenData g = garden.Load();
        Assert.Equal((PlantKind.Sunflower, 90, 50, 2), (Assert.Single(g.Plants).Kind, g.Plants[0].Minutes, g.MinutesToday, g.SessionsToday));
        Assert.Null(g.Unfinished);
        Assert.Equal(0, g.Recover(new DateTime(2026, 12, 27, 18, 0, 0)));
        GamesData s = games.Load();
        Assert.Equal((5, 3, 4), (s.Scores["Hands-Riko"].You, s.Scores["Hands-Riko"].Rival, s.CupBest));
        RikoSettings r = settings.Load();
        Assert.Equal((true, Temper.Playful, 35, true, "cs2.exe", "Sam", ""), (r.FirstRunDone, r.Temper, r.Volume, r.DarkMode, r.MyGames, r.UserName, r.Screen));

        foreach (IMemoryFile file in new IMemoryFile[] { wallet, todo, garden, games, settings }) Assert.False(file.WasDamaged, file.Path);

        // Written by 1.8.1 and read again: the same.
        wallet.Save(w); garden.Save(g);
        Assert.Equal(8421, new WalletStore(wallet.Path).Load().Seeds);
        Assert.Equal(g.Plants[0].Id, new GardenStore(garden.Path).Load().Plants[0].Id);
    }
}
