namespace Riko.Core;

/// <summary>
/// Decides when Riko goes quiet for a game. It only looks at the NAMES of running programs
/// (the same list Task Manager shows). It never opens, reads or touches any other program.
/// </summary>
public static class GameRules
{
    /// <summary>
    /// Anti-cheat programs that only run while their game runs. When one is running, a protected
    /// game is open (fullscreen or windowed), so Riko hides and does nothing.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string> AntiCheats = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["beservice.exe"] = "BattlEye",
        ["beservice_x64.exe"] = "BattlEye",
        ["easyanticheat.exe"] = "Easy Anti-Cheat",
        ["easyanticheat_eos.exe"] = "Easy Anti-Cheat",
        ["start_protected_game.exe"] = "Easy Anti-Cheat",
        // Ubisoft's own anti-cheat (Sentinel), in Rainbow Six Siege since September 2026. Ubisoft says
        // it only runs while the game runs.
        ["sen_service.exe"] = "Ubisoft Anti-Cheat",
        ["sen_launcher.exe"] = "Ubisoft Anti-Cheat",
    };

    /// <summary>
    /// Games Riko always recognizes by their own program name. Valorant is matched by its game,
    /// not by Vanguard, because Vanguard keeps running even when you're not playing.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string> KnownGames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["rainbowsix.exe"] = "Rainbow Six Siege",
        ["rainbowsix_be.exe"] = "Rainbow Six Siege",
        ["rainbowsix_vulkan.exe"] = "Rainbow Six Siege",
        ["valorant-win64-shipping.exe"] = "Valorant",
        ["league of legends.exe"] = "League of Legends",
        ["cs2.exe"] = "Counter-Strike 2",
        ["fortniteclient-win64-shipping.exe"] = "Fortnite",
        ["r5apex.exe"] = "Apex Legends",
        ["r5apex_dx12.exe"] = "Apex Legends",
        ["cod.exe"] = "Call of Duty",
        ["overwatch.exe"] = "Overwatch",
        ["tslgame.exe"] = "PUBG",
        ["gta5.exe"] = "GTA V",
        ["gta5_enhanced.exe"] = "GTA V",
        ["rocketleague.exe"] = "Rocket League",
        ["bf6.exe"] = "Battlefield 6",
        ["destiny2.exe"] = "Destiny 2",
        ["marvel-win64-shipping.exe"] = "Marvel Rivals",
    };

    /// <summary>
    /// A known game's name, or null. Rainbow Six Siege has several programs (RainbowSix.exe, _BE, _Vulkan,
    /// Helper...), so anything that starts like that counts, also ones a future update adds.
    /// </summary>
    public static string? KnownGame(string program) =>
        KnownGames.TryGetValue(program, out var game) ? game :
        program.StartsWith("rainbowsix", StringComparison.OrdinalIgnoreCase) ? "Rainbow Six Siege" : null;

    /// <summary>
    /// Turns what you typed in Settings into program names: separated by commas, semicolons or
    /// new lines; a folder path is reduced to its file name; ".exe" is added when missing.
    /// </summary>
    public static IReadOnlyList<string> ParseList(string? text)
    {
        var names = new List<string>();
        if (string.IsNullOrWhiteSpace(text)) return names;
        foreach (string raw in text.Split(new[] { ',', ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries))
        {
            string name = raw.Trim().Trim('"').Trim();
            int slash = Math.Max(name.LastIndexOf('\\'), name.LastIndexOf('/'));
            if (slash >= 0) name = name[(slash + 1)..];
            if (name.Length == 0) continue;
            if (!name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) name += ".exe";
            if (!names.Contains(name, StringComparer.OrdinalIgnoreCase)) names.Add(name);
        }
        return names;
    }

    /// <summary>
    /// Why Riko should be quiet right now (e.g. "BattlEye"), or null when no game is running.
    /// </summary>
    public static string? QuietReason(IEnumerable<string> runningPrograms, IReadOnlyList<string> myGames)
    {
        string? found = null;
        foreach (string program in runningPrograms)
        {
            if (AntiCheats.TryGetValue(program, out var antiCheat)) return antiCheat;   // strongest sign: stop here
            found ??= KnownGame(program);
            if (found is null)
            {
                foreach (string mine in myGames)
                {
                    if (string.Equals(mine, program, StringComparison.OrdinalIgnoreCase))
                    {
                        found = program;
                        break;
                    }
                }
            }
        }
        return found;
    }
}
