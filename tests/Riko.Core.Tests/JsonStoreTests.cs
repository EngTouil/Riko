using Riko.Core;

namespace Riko.Core.Tests;

public sealed class JsonStoreTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "riko-tests-" + Guid.NewGuid());
    private string File_(string name) => Path.Combine(_folder, name);

    public JsonStoreTests() => Directory.CreateDirectory(_folder);
    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void BrokenTodoFile_IsKept_WhenANewOneIsSaved()
    {
        string path = File_("todo.json");
        File.WriteAllText(path, "{ \"Items\": [ { \"Text\": \"my homew");
        var store = new TodoStore(path);
        TodoList list = store.Load();
        Assert.Empty(list.Items);

        list.Add("new task");
        store.Save(list);
        Assert.Contains("my homew", File.ReadAllText(path + ".broken"));
        Assert.Single(new TodoStore(path).Load().Items);
    }

    // ------------------------------------------------------------------ a copy of every day

    private static readonly DateTime Today = new(2026, 12, 27, 9, 30, 0);

    /// <summary>A to-do file with one task, and its copy of that day.</summary>
    private TodoStore Day(DateTime day, string task)
    {
        var store = new TodoStore(File_("todo.json"));
        var list = new TodoList();
        list.Add(task);
        store.Save(list);
        store.KeepCopy(day);
        return store;
    }

    private string[] CopiesNow => Directory.GetFiles(File_("copies")).Select(f => Path.GetFileName(f)!).Order().ToArray();

    [Theory]
    [InlineData("{ \"Items\": [ { \"Text\": \"hal")]      // cut off
    [InlineData("")]
    [InlineData("null")]
    [InlineData("\0\0\0\0\0\0\0\0")]                   // after a power cut
    [InlineData("{ \"Items\": [ { \"Text\": \"x\", \"FocusMinutes\": \"many\" } ] }")]      // one wrong value
    public void DamagedFile_GetsTheNewestCopy_AndIsKept(string damage)
    {
        Day(Today.AddDays(-2), "older");
        Day(Today.AddDays(-1), "yesterday");
        File.WriteAllText(File_("todo.json"), damage);

        var store = new TodoStore(File_("todo.json"));
        Assert.Equal("yesterday", Assert.Single(store.Load().Items).Text);
        Assert.True(store.WasDamaged);
        Assert.Equal(Today.AddDays(-1).Date, store.CopyFrom);
        Assert.Equal(damage, File.ReadAllText(File_("todo.json.broken")));

        // Good again, without a new save: the next start says nothing.
        var next = new TodoStore(File_("todo.json"));
        Assert.Equal("yesterday", Assert.Single(next.Load().Items).Text);
        Assert.False(next.WasDamaged);
    }

    [Fact]
    public void DamagedCopy_IsSkipped()
    {
        Day(Today.AddDays(-2), "older");
        Day(Today.AddDays(-1), "yesterday");
        File.WriteAllText(File_("todo.json"), "{");
        File.WriteAllText(Path.Combine(File_("copies"), "todo.2026-12-26.json"), "{ also bad");
        var store = new TodoStore(File_("todo.json"));
        Assert.Equal("older", Assert.Single(store.Load().Items).Text);
        Assert.Equal(Today.AddDays(-2).Date, store.CopyFrom);
    }

    [Fact]
    public void WithoutACopy_ItStartsFresh_AndSaysSo()
    {
        File.WriteAllText(File_("todo.json"), "{");
        var store = new TodoStore(File_("todo.json"));
        Assert.Empty(store.Load().Items);
        Assert.True(store.WasDamaged);
        Assert.Null(store.CopyFrom);
        Assert.Equal("{", File.ReadAllText(File_("todo.json.broken")));
    }

    [Fact]
    public void Copies_OneADay_AndOnlyTheLastThree()
    {
        for (int d = 5; d >= 0; d--) Day(Today.AddDays(-d), "day " + d);
        Day(Today, "later today");       // today has its copy already
        Assert.Equal(new[] { "todo.2026-12-25.json", "todo.2026-12-26.json", "todo.2026-12-27.json" }, CopiesNow);
        Assert.Contains("day 0", File.ReadAllText(Path.Combine(File_("copies"), "todo.2026-12-27.json")));
    }

    [Fact]
    public void Copies_NeverOfADamagedFile_AndNotFromTheFuture()
    {
        TodoStore store = Day(new DateTime(2099, 1, 1), "wrong clock");
        File.WriteAllText(store.Path, "{");
        store.KeepCopy(Today);
        Assert.Equal(new[] { "todo.2099-01-01.json" }, CopiesNow);
        Day(Today, "right clock");
        Assert.Equal(new[] { "todo.2026-12-27.json" }, CopiesNow);
    }

    [Fact]
    public void EveryFileHasItsOwnCopies()
    {
        Day(Today, "a task");
        var garden = new GardenStore(File_("garden.json"));
        garden.Save(new GardenData());
        garden.KeepCopy(Today);
        File.WriteAllText(garden.Path, "{");
        Assert.Empty(new GardenStore(garden.Path).Load().Plants);
        Assert.False(File.Exists(File_("todo.json.broken")));
    }

    [Fact]
    public void TheMessage_SaysWhatHappened()
    {
        Day(Today.AddDays(-1), "yesterday");
        File.WriteAllText(File_("todo.json"), "{");
        File.WriteAllText(File_("garden.json"), "{");
        var todo = new TodoStore(File_("todo.json"));
        var garden = new GardenStore(File_("garden.json"));
        var games = new GamesStore(File_("games.json"));
        todo.Load(); garden.Load(); games.Load();
        string words = DamagedFiles.Words([("To-do list", todo), ("Plants", garden), ("Game scores", games)])!;
        Assert.Contains("2 of my memory files", words);
        Assert.Contains("To-do list: I put back my copy from 26 Dec 2026", words);
        Assert.Contains("Plants: I had no copy yet", words);
        Assert.DoesNotContain("Game scores", words);
        Assert.Null(DamagedFiles.Words([("Game scores", games)]));      // a missing file is no damage
    }

    /// <summary>After "Restore", the app still runs for a moment with the old memories.</summary>
    [Fact]
    public void AClosedFile_IsNotWrittenAnymore()
    {
        TodoStore store = Day(Today.AddDays(-1), "old");
        File.WriteAllText(store.Path, "{ \"Items\": [ { \"Text\": \"restored\" } ] }");
        store.Close();
        store.Save(new TodoList());
        store.KeepCopy(Today);
        Assert.Equal("restored", Assert.Single(new TodoStore(store.Path).Load().Items).Text);
        Assert.Single(CopiesNow);
    }

    [Fact]
    public void GoodFile_LeavesNoCopy()
    {
        string path = File_("todo.json");
        var store = new TodoStore(path);
        store.Save(new TodoList());
        store.Load();
        store.Save(new TodoList());
        Assert.False(File.Exists(path + ".broken"));
    }

    [Fact]
    public void FileInUseForAMoment_IsStillRead()
    {
        string path = File_("todo.json");
        var list = new TodoList();
        list.Add("keep me");
        new TodoStore(path).Save(list);

        var busy = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);
        // Its own thread: on a busy PC a Task can start too late, and then the test fails for no reason.
        var other = new Thread(() => { Thread.Sleep(60); busy.Dispose(); });
        other.Start();
        Assert.Single(new TodoStore(path).Load().Items);
        other.Join();
    }

    [Fact]
    public void MissingParts_AreRepaired()
    {
        File.WriteAllText(File_("todo.json"), "{ \"Items\": null }");
        Assert.Empty(new TodoStore(File_("todo.json")).Load().Items);

        File.WriteAllText(File_("flock.json"), "{ \"Friend\": { \"Name\": \"Wishi\", \"Mood\": null, \"Log\": null } }");
        FlockFriend friend = new FlockStore(File_("flock.json")).Load().Friend!;
        Assert.Equal("Wishi", friend.Name);
        Assert.NotNull(friend.Mood);
    }
}

public class CanStandOnTests
{
    private static readonly PixelRect Work = new(0, 0, 1920, 1040);

    [Theory]
    [InlineData(300, 200, 1100, true)]     // a normal window
    [InlineData(0, 0, 1920, false)]        // maximized: no room above
    [InlineData(300, 60, 1100, false)]     // dragged too high
    [InlineData(1900, 200, 2600, false)]   // almost all off-screen
    [InlineData(300, 1038, 1100, false)]   // dragged below the taskbar
    public void NeedsRoomAboveAndWidth(int left, int top, int right, bool ok) =>
        Assert.Equal(ok, PerchPlanner.CanStandOn(new PixelRect(left, top, right, top + 600), Work, minWidth: 72, headroom: 72));
}
