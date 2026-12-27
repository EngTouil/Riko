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
