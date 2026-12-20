namespace Riko.Core;

/// <summary>
/// The little thoughts Riko shares when you go back to your desktop. Most are Riko's own words;
/// a few are well-known sayings whose source is clear (proverbs, or quotes with a known origin).
/// </summary>
public static class Quotes
{
    /// <summary>Riko's own words: life, not giving up, studying, self-care, and some bird wisdom.</summary>
    public static readonly string[] Riko =
    {
        // life and not giving up
        "Small steps still move you forward. I have tiny wings and I still fly!",
        "Bad days are just days. Tomorrow gets a fresh sky.",
        "You don't have to be fast. You just have to keep going.",
        "Every expert was once a beginner who didn't quit.",
        "Falling is part of flying. Ask any baby bird.",
        "You've survived every hard day so far. That's a perfect record.",
        "It's okay to start again. The sun does it every morning.",
        "Doubt is loud, but your effort is louder.",
        "The view is always better after the climb.",
        "Slow progress is still progress. I waddle, and I still get there.",
        "One brave step today beats a perfect plan tomorrow.",
        "You're allowed to be proud of how far you've come.",
        "Storms pass. Birds know. Wait it out, then fly.",
        "Your future self is cheering for what you do today.",
        "Hard things are hard. You're doing them anyway. That's strength.",
        "Not every day is a big win. Some days, showing up is the win.",
        "Comparing is the thief of joy. Fly your own route.",
        "Mistakes are just lessons wearing a silly hat.",
        "Dreams don't work unless you do. Little by little!",
        "Be patient with yourself. Feathers take time to grow.",
        // studying, exams and hard work
        "One more chapter. Then a snack. That's the deal.",
        "Exams test what you know today, not what you can become.",
        "Confused? Good. That's the feeling of learning.",
        "Break the big task into tiny seeds. Peck one at a time.",
        "Every bug you fix makes you a better engineer.",
        "Focus for 25 minutes. I'll put on my glasses too.",
        "You don't need to understand it all today. Just the next part.",
        "Practice beats talent when talent doesn't practice.",
        "Hard work is quiet. Results make the noise.",
        "Write it down. Your brain is for thinking, not for storing lists.",
        "The best time to review was yesterday. The second best is now.",
        "Ask the question. Someone else was wondering too.",
        "Done is better than perfect. You can polish it later.",
        "Today's struggle is tomorrow's 'that was easy'.",
        "Close the tabs you don't need. Me included, if you must.",
        "Tiny progress every day adds up to big results.",
        // self-care
        "Have you had some water? I'll wait.",
        "Rest is part of the work, not a break from it.",
        "Stretch your wings! I mean... your shoulders.",
        "Blink a few times. Look far away. Your eyes say thanks.",
        "Be kind to yourself. You're doing better than you think.",
        "Eat something good. Brains run on snacks too.",
        "A short walk can untangle a long problem.",
        "Sleep is a superpower. Use it tonight.",
        "It's okay to take a break. The world will wait 5 minutes.",
        "Breathe in... breathe out. Good. Now carry on, champion.",
        "You matter more than your to-do list.",
        "Talk to someone you love today. It helps more than you think.",
        "Your worth isn't measured in grades or likes.",
        "Sit up straight! ...says the bird who slouches on windows.",
        // bird wisdom
        "A bird sitting on a branch trusts its wings, not the branch.",
        "Early bird gets the worm. Late bird gets to sleep in. Both are valid.",
        "If at first you don't succeed, flap harder.",
        "I can't read, but I believe in you.",
        "I'm small, gray and fluffy, and I still steal cursors. Anything is possible.",
        "Life is short. Steal the cursor.",
        "Chirp loud about what you love.",
        "Even birds take rests between flights.",
        "Your nest is wherever you feel safe. Make your space cozy.",
        "Every flock started with one bird who said 'let's go'.",
        "Don't let anyone clip your wings. Including you.",
        "Some days you're the bird, some days you're the window. Keep going.",
        "Fluff up, stand tall, face the day.",
        "Seeds are tiny, but look what they become.",
        "I believe in you more than I believe in breadcrumbs. And I love breadcrumbs.",
    };

    /// <summary>Well-known sayings with a clear source.</summary>
    public static readonly string[] Famous =
    {
        "Fall seven times, stand up eight. (Japanese proverb)",
        "Rome wasn't built in a day. (Proverb)",
        "Slow and steady wins the race. (Aesop's tortoise)",
        "Where there's a will, there's a way. (Proverb)",
        "The best time to plant a tree was 20 years ago. The second best time is now. (Proverb)",
        "Well done is better than well said. (Benjamin Franklin)",
        "Life is like riding a bicycle. To keep your balance, you must keep moving. (Albert Einstein, in a letter to his son)",
        "The only way to do great work is to love what you do. (Steve Jobs, 2005)",
        "Hope is the thing with feathers that perches in the soul. (Emily Dickinson)",
        "We are what we repeatedly do. Excellence, then, is not an act, but a habit. (Will Durant)",
    };

    /// <summary>What the friend sometimes adds after Riko's thought.</summary>
    public static readonly string[] FriendReplies = { "So true!", "Yeah!", "Wise words!", "Mhm mhm!", "I agree!", "Deep..." };
}

/// <summary>
/// Picks quotes without repeats until every one has been shown (a shuffled bag), so the same
/// line doesn't come back twice in a row.
/// </summary>
public sealed class QuoteBag
{
    private readonly Random _rng;
    private readonly string[] _all;
    private readonly List<string> _bag = new();
    private string? _last;

    public QuoteBag(Random rng, IEnumerable<string> quotes)
    {
        _rng = rng;
        _all = quotes.ToArray();
        if (_all.Length == 0) throw new ArgumentException("No quotes.", nameof(quotes));
    }

    /// <summary>All of Riko's lines plus the famous sayings.</summary>
    public static QuoteBag Default(Random rng) => new(rng, Quotes.Riko.Concat(Quotes.Famous));

    public string Next()
    {
        if (_bag.Count == 0)
        {
            _bag.AddRange(_all.OrderBy(_ => _rng.Next()));
            // Never start a new round with the line we just said.
            if (_bag.Count > 1 && _bag[^1] == _last) (_bag[0], _bag[^1]) = (_bag[^1], _bag[0]);
        }
        string quote = _bag[^1];
        _bag.RemoveAt(_bag.Count - 1);
        _last = quote;
        return quote;
    }
}
