using System;
using Riko.Core;

namespace Riko.App;

/// <summary>What is special about today: a birthday, a holiday. The rooms, the birds and the greetings all ask here.</summary>
public static class SpecialDay
{
    private static RikoSettings _settings = new();
    private static DateTime _firstMet = DateTime.Now;

    public static Holiday Holiday { get; private set; }
    public static Birthday Birthday { get; private set; }
    /// <summary>What Riko calls you, or empty.</summary>
    public static string Name => _settings.UserName;

    /// <summary>A holiday or a birthday began or ended.</summary>
    public static event Action? Changed;

    public static void Apply(RikoSettings settings, DateTime firstMet)
    {
        _settings = settings.Clone();
        _firstMet = firstMet;
        Look();
    }

    /// <summary>Called every minute, so midnight brings the party.</summary>
    public static void Look()
    {
        DateTime now = Clock.Now;
        Holiday holiday = Holidays.On(now, _settings.NewYear, _settings.Ramadan, _settings.Eid, _settings.MoonShift);
        Birthday birthday = Birthdays.On(now, _settings.BirthMonth, _settings.BirthDay, _firstMet);
        if (holiday == Holiday && birthday == Birthday) return;
        Holiday = holiday;
        Birthday = birthday;
        Changed?.Invoke();
    }

    /// <summary>The animation in today's clothes: a party hat on a birthday, the nightcap at night, otherwise what you chose.</summary>
    public static string Dress(string animation, bool night)
    {
        string outfit = Wardrobe.Of(animation.StartsWith("friend_"));
        if (Birthday == Birthday.None && !night) return SpriteAssets.Wear(animation, outfit);
        string dressed = animation + (Birthday != Birthday.None ? "_party" : "_night");
        return SpriteAssets.Dye(SpriteAssets.Manifest.Animations.ContainsKey(dressed) ? dressed : animation, SpriteAssets.Split(outfit).Feathers);
    }

    /// <summary>You chose something else for a bird: everybody looks again.</summary>
    public static void ClothesChanged() => Changed?.Invoke();

    /// <summary>One name per special day, so each is greeted once. New Year's Eve and New Year's Day are the same one.</summary>
    private static string Key(string what) => $"{what}-{Clock.Now.AddDays(1).Year}";

    /// <summary>The words for today, if Riko didn't say them yet (<paramref name="home"/> remembers), or null.</summary>
    /// <param name="inRoom">In his room, next to the cake. Otherwise on your desktop.</param>
    public static string? Greeting(HomeData home, bool inRoom)
    {
        if (Birthday != Birthday.None)
        {
            int years = Clock.Now.Year - _firstMet.Year;
            return home.Greet(Key($"{Birthday}{(inRoom ? "" : "-desktop")}")) ? Birthdays.Greeting(Birthday, Name, years, inRoom) : null;
        }
        if (Holiday == Holiday.None || !home.Greet(Key(Holiday.ToString()))) return null;
        return Holidays.Greeting(Holiday, Name, inRoom, Outside.TimeOf(Clock.Now) == SkyTime.Night);
    }

    /// <summary>Confetti the first time you open the window on a birthday.</summary>
    public static bool WantsConfetti(HomeData home) => Birthday != Birthday.None && home.Greet(Key($"{Birthday}-confetti"));
}
