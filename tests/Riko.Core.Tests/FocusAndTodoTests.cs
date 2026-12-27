using Riko.Core;

namespace Riko.Core.Tests;

public class FocusSessionTests
{
    private static readonly DateTime T0 = new(2026, 12, 20, 9, 0, 0);

    [Fact]
    public void FocusThenBreakThenOff()
    {
        var session = new FocusSession();
        session.Start(FocusPreset.Short, T0);

        Assert.Equal(FocusEvent.None, session.Update(T0.AddMinutes(24)));
        Assert.True(session.IsFocusing);

        Assert.Equal(FocusEvent.FocusEnded, session.Update(T0.AddMinutes(25)));
        Assert.Equal(FocusPhase.Break, session.Phase);

        Assert.Equal(FocusEvent.None, session.Update(T0.AddMinutes(29)));
        Assert.Equal(FocusEvent.BreakEnded, session.Update(T0.AddMinutes(30)));
        Assert.Equal(FocusPhase.Off, session.Phase);
    }

    [Fact]
    public void StatusShowsMinutesLeft()
    {
        var session = new FocusSession();
        session.Start(FocusPreset.Deep, T0);
        Assert.Equal("Focus · 72 min left", session.Status(T0.AddMinutes(18)));
    }

    [Fact]
    public void StoppingEndsEverything()
    {
        var session = new FocusSession();
        session.Start(FocusPreset.Long, T0);
        session.Stop();
        Assert.Equal(FocusEvent.None, session.Update(T0.AddHours(2)));
        Assert.Equal(TimeSpan.Zero, session.Remaining(T0));
    }
}

public class WorkClockTests
{
    private TimeSpan _steady = TimeSpan.FromHours(5);
    private readonly WorkClock _clock;
    private readonly FocusSession _session = new();

    public WorkClockTests() => _clock = new WorkClock(() => _steady);

    /// <summary>The timer of the app: a tick every second. Returns what happened last.</summary>
    private FocusEvent Work(double minutes)
    {
        for (int i = 0; i < minutes * 60; i++)
        {
            _steady += TimeSpan.FromSeconds(1);
            _session.Slept(_clock.Tick(), _clock.Now);
            if (_session.Update(_clock.Now) is not FocusEvent.None and var happened) return happened;
        }
        return FocusEvent.None;
    }

    /// <summary>The PC sleeps: no ticks. True if the focus was paused for it.</summary>
    private bool Sleep(TimeSpan time)
    {
        _steady += time;
        return _session.Slept(_clock.Tick(), _clock.Now);
    }

    [Fact]
    public void Sleeping_PausesTheFocus_AndCountsNothing()
    {
        _session.Start(FocusPreset.Short, _clock.Now);
        Work(1);
        Assert.True(Sleep(TimeSpan.FromHours(3)));
        Assert.True(_session.IsPaused);
        Assert.Equal(FocusEvent.None, Work(60));                       // awake again, but you didn't press Resume
        Assert.Equal(1, _session.Worked(_clock.Now).TotalMinutes, 2);

        _session.Resume(_clock.Now);
        Assert.Equal(FocusEvent.None, Work(23.9));
        Assert.Equal(FocusEvent.FocusEnded, Work(0.2));                // 25 real minutes, not one less
    }

    [Fact]
    public void TheTimeOnTheBoard_StandsStill_RightAfterSleeping()
    {
        _session.Start(FocusPreset.Short, _clock.Now);
        Work(10);
        _steady += TimeSpan.FromHours(8);                              // the window looks before the timer ticks
        Assert.Equal(15, _session.Remaining(_clock.Now).TotalMinutes, 2);
    }

    [Fact]
    public void ABreak_GoesOn_WhileThePcSleeps()
    {
        _session.Start(FocusPreset.Short, _clock.Now);
        Assert.Equal(FocusEvent.FocusEnded, Work(26));
        Assert.False(Sleep(TimeSpan.FromMinutes(20)));
        Assert.Equal(FocusEvent.BreakEnded, Work(0.1));
    }

    [Fact]
    public void AShortHang_IsNoSleep()
    {
        _session.Start(FocusPreset.Short, _clock.Now);
        Assert.False(Sleep(TimeSpan.FromSeconds(20)));
        Assert.Equal(20, _session.Worked(_clock.Now).TotalSeconds, 2);
    }

    [Fact]
    public void AlreadyPaused_StaysAsItWas()
    {
        _session.Start(FocusPreset.Short, _clock.Now);
        Work(5);
        _session.Pause(_clock.Now);
        Assert.False(Sleep(TimeSpan.FromHours(1)));
        Assert.Equal(20, _session.Remaining(_clock.Now).TotalMinutes, 2);
    }

    /// <summary>The clock of the PC can't change it, because nobody asks it: also not in the app.</summary>
    [Fact]
    public void TheRealClock_OnlyGoesForward()
    {
        var clock = new WorkClock();
        DateTime before = clock.Now;
        Thread.Sleep(20);
        Assert.Equal(TimeSpan.Zero, clock.Tick());
        Assert.InRange((clock.Now - before).TotalMilliseconds, 15, 5000);
        clock.Restart();
        Assert.InRange((clock.Now - before).TotalMilliseconds, 15, 5000);
    }
}

public class TodoTests
{
    [Fact]
    public void AddToggleRemove()
    {
        var list = new TodoList();
        var a = list.Add("  Finish TP3  ")!;
        var b = list.Add("Revise TCP/IP")!;
        Assert.Null(list.Add("   "));
        Assert.Equal("Finish TP3", a.Text);

        list.Toggle(a.Id);
        Assert.Equal(new[] { b.Id }, list.Open().Select(i => i.Id).ToArray());
        Assert.Equal(new[] { a.Id }, list.Finished().Select(i => i.Id).ToArray());

        list.Remove(i => i.Id == b.Id);
        Assert.Single(list.Items);
    }

    [Fact]
    public void SavesAndLoads()
    {
        string path = Path.Combine(Path.GetTempPath(), $"riko-todo-{Guid.NewGuid():N}.json");
        var list = new TodoList();
        list.Add("Study C#");
        new TodoStore(path).Save(list);

        var loaded = new TodoStore(path).Load();
        Assert.Equal("Study C#", loaded.Items.Single().Text);
        File.Delete(path);
    }
}

public class FocusPauseTests
{
    private static readonly DateTime T0 = new(2026, 12, 20, 9, 0, 0);

    [Fact]
    public void PausedTimeDoesNotCount()
    {
        var session = new FocusSession();
        session.Start(FocusPreset.Short, T0);
        session.Pause(T0.AddMinutes(10));                       // 15 min left
        Assert.Equal(FocusEvent.None, session.Update(T0.AddMinutes(40)));
        Assert.Equal(TimeSpan.FromMinutes(15), session.Remaining(T0.AddMinutes(40)));

        session.Resume(T0.AddMinutes(40));
        Assert.Equal(FocusEvent.None, session.Update(T0.AddMinutes(54)));
        Assert.Equal(FocusEvent.FocusEnded, session.Update(T0.AddMinutes(55)));
    }

    [Fact]
    public void StatusSaysPaused()
    {
        var session = new FocusSession();
        session.Start(FocusPreset.Short, T0);
        session.Pause(T0.AddMinutes(5));
        Assert.Equal("Focus · paused (20 min left)", session.Status(T0.AddMinutes(30)));
        Assert.Equal(TimeSpan.FromMinutes(25), session.PhaseLength);
    }
}

public class TodoOrderTests
{
    [Fact]
    public void MoveDownLandsAfterTarget()
    {
        var list = new TodoList();
        var c = list.Add("c")!; var b = list.Add("b")!; var a = list.Add("a")!;   // new ones come first
        list.Move(a.Id, c.Id);
        Assert.Equal(new[] { "b", "c", "a" }, list.Items.Select(i => i.Text).ToArray());
    }

    [Fact]
    public void MoveUpLandsBeforeTarget()
    {
        var list = new TodoList();
        var c = list.Add("c")!; var b = list.Add("b")!; var a = list.Add("a")!;   // new ones come first
        list.Move(c.Id, a.Id);
        Assert.Equal(new[] { "c", "a", "b" }, list.Items.Select(i => i.Text).ToArray());
    }

    [Fact]
    public void TodayCountsOnlyTasksDoneToday()
    {
        var now = new DateTime(2026, 12, 20, 15, 0, 0);
        var list = new TodoList();
        var a = list.Add("a")!; var b = list.Add("b")!; list.Add("c");
        list.Toggle(a.Id, now);
        list.Toggle(b.Id, now.AddDays(-1));
        Assert.Equal((1, 2), list.Today(now));
    }
}

public class MoodTests
{
    [Fact]
    public void SleepingRestoresEnergy()
    {
        var mood = new RikoMood { Energy = 10 };
        mood.Update(TimeSpan.FromMinutes(30), MoodActivity.Sleeping);
        Assert.Equal(70, mood.Energy, 3);
    }

    [Fact]
    public void BeingAloneGetsBoringAndSad()
    {
        var mood = new RikoMood { Boredom = 70, Happiness = 50 };
        mood.Update(TimeSpan.FromMinutes(10), MoodActivity.Awake);
        Assert.True(mood.IsBored);
        Assert.True(mood.Happiness < 50);
    }

    [Fact]
    public void ValuesStayBetweenZeroAndHundred()
    {
        var mood = new RikoMood();
        mood.Update(TimeSpan.FromHours(30), MoodActivity.Dancing);
        Assert.InRange(mood.Energy, 0, 100);
        Assert.InRange(mood.Happiness, 0, 100);
        Assert.Equal(0, mood.Boredom);
    }

    [Fact]
    public void ClosedTimeCountsAsANapUpTo12Hours()
    {
        var now = new DateTime(2026, 12, 20, 9, 0, 0);
        var mood = new RikoMood { Energy = 0, LastUpdate = now.AddDays(-3) };
        mood.CatchUp(now);
        Assert.Equal(100, mood.Energy);
        Assert.Equal(now, mood.LastUpdate);
    }

    [Fact]
    public void FinishingFocusMakesRikoHappier()
    {
        var mood = new RikoMood { Happiness = 50 };
        mood.FocusCompleted();
        Assert.Equal(65, mood.Happiness);
    }
}

public class TodoPageTests
{
    private static readonly DateTime Now = new(2026, 12, 22, 15, 0, 0);
    private static string[] Texts(IEnumerable<TodoItem> items) => items.Select(i => i.Text).ToArray();

    [Fact]
    public void StarredStaysOnTopAndGroupsDontMix()
    {
        var list = new TodoList();
        list.AddLines("a\nb\nc");
        TodoItem Get(string t) => list.Items.Single(i => i.Text == t);
        list.ToggleStar(Get("c").Id);
        list.ToggleStar(Get("b").Id);
        list.Add("new");
        Assert.Equal(new[] { "b", "c", "new", "a" }, Texts(list.Open()));
        list.Move(Get("a").Id, Get("b").Id);                       // a normal one can't be dragged between the stars
        Assert.Equal(new[] { "b", "c", "new", "a" }, Texts(list.Open()));
        list.MoveToTop(Get("a").Id);
        Assert.Equal(new[] { "b", "c", "a", "new" }, Texts(list.Open()));
        list.ToggleStar(Get("b").Id);
        Assert.Equal("c", list.Open().First().Text);
    }

    [Fact]
    public void PastingAListMakesOneTaskPerLine()
    {
        var list = new TodoList();
        list.AddLines("- milk\r\n* bread\r\n\r\n  2. call mom\n[ ] pay the bill\n- [x] 3D plot\n-5 degrees\n10 pages");
        Assert.Equal(new[] { "milk", "bread", "call mom", "pay the bill", "3D plot", "-5 degrees", "10 pages" }, Texts(list.Open()));
        Assert.Equal(TodoList.MaxPaste, list.AddLines(string.Join("\n", Enumerable.Range(0, 500))).Count);
    }

    [Fact]
    public void UndoPutsEverythingBackInPlace()
    {
        var list = new TodoList();
        list.AddLines("a\nb\nc\nd");
        var gone = list.Remove(i => i.Text is "b" or "d");
        Assert.Equal(new[] { "a", "c" }, Texts(list.Items));
        list.Restore(gone);
        list.Restore(gone);                                        // twice does nothing more
        Assert.Equal(new[] { "a", "b", "c", "d" }, Texts(list.Items));

        var all = list.Remove(_ => true);
        list.Add("new");
        list.Restore(all);
        Assert.Equal(5, list.Items.Count);
    }

    [Fact]
    public void UncheckingReturnsToTheOldPlace()
    {
        var list = new TodoList();
        list.AddLines("a\nb\nc");
        Guid b = list.Items[1].Id;
        list.Toggle(b, Now);
        Assert.Equal(new[] { "a", "c" }, Texts(list.Open()));
        list.Toggle(b, Now);
        Assert.Equal(new[] { "a", "b", "c" }, Texts(list.Open()));
    }

    [Fact]
    public void FinishedTasksGoAwayAfterAWeek()
    {
        var list = new TodoList();
        list.AddLines("old\nweek\nopen");
        list.Toggle(list.Items[0].Id, Now.AddDays(-8));
        list.Toggle(list.Items[1].Id, Now.AddDays(-7));
        Assert.True(list.TidyUp(Now));
        Assert.False(list.TidyUp(Now));
        Assert.Equal(new[] { "week", "open" }, Texts(list.Items));
    }

    [Fact]
    public void RenameKeepsTheTaskAndIgnoresEmptyText()
    {
        var list = new TodoList();
        TodoItem a = list.Add("a")!;
        Assert.False(list.Rename(a.Id, "   "));
        Assert.True(list.Rename(a.Id, " better "));
        Assert.Equal("better", a.Text);
    }

    [Theory]
    [InlineData(0, "")]
    [InlineData(50, "50 min focused")]
    [InlineData(120, "2 h focused")]
    [InlineData(75, "1 h 15 min focused")]
    public void SaysHowLongYouFocused(int minutes, string text) =>
        Assert.Equal(text, new TodoItem { FocusMinutes = minutes }.FocusText());

    [Fact]
    public void SaysWhenItWasDone()
    {
        Assert.Equal("Today", TodoList.DayText(Now.AddHours(-5), Now));
        Assert.Equal("Yesterday", TodoList.DayText(Now.AddHours(-20), Now));
        Assert.Equal("Fri 18 Dec", TodoList.DayText(Now.AddDays(-4), Now));
    }
}
