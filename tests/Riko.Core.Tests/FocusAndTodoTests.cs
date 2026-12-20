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
        Assert.Equal(new[] { b.Id, a.Id }, list.Ordered().Select(i => i.Id).ToArray());   // done tasks go last

        list.Remove(b.Id);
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
