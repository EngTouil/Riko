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
    };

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
            if (found is null && KnownGames.TryGetValue(program, out var game)) found = game;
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
