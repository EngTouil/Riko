using System.Text.Json;

namespace Riko.Core;

public sealed class TodoItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Text { get; set; } = "";
    public bool Done { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    /// <summary>When it was checked off (null while open).</summary>
    public DateTime? DoneAt { get; set; }
}

/// <summary>
/// The to-do list: add, check off, delete, reorder. The order of <see cref="Items"/> is the
/// order you see. Saved as todo.json next to settings.json.
/// </summary>
public sealed class TodoList
{
    public const int MaxLength = 200;

    public List<TodoItem> Items { get; set; } = new();

    /// <summary>Adds a task. Empty text is ignored; very long text is cut. Returns the new item, or null.</summary>
    public TodoItem? Add(string text)
    {
        text = (text ?? "").Trim();
        if (text.Length == 0) return null;
        if (text.Length > MaxLength) text = text[..MaxLength];
        var item = new TodoItem { Text = text };
        Items.Add(item);
        return item;
    }

    /// <summary>Checks a task off or back on. Returns true if it is now done.</summary>
    public bool Toggle(Guid id, DateTime? now = null)
    {
        var item = Items.Find(i => i.Id == id);
        if (item is null) return false;
        item.Done = !item.Done;
        item.DoneAt = item.Done ? now ?? DateTime.Now : null;
        return item.Done;
    }

    /// <summary>Moves a task to where <paramref name="targetId"/> is (dragging a row onto another).</summary>
    public void Move(Guid id, Guid targetId)
    {
        if (id == targetId) return;
        int from = Items.FindIndex(i => i.Id == id);
        int to = Items.FindIndex(i => i.Id == targetId);
        if (from < 0 || to < 0) return;
        TodoItem item = Items[from];
        Items.RemoveAt(from);
        Items.Insert(to, item);   // moving down lands after the target, moving up before it
    }

    /// <summary>"2 of 5 done today": tasks checked off today, out of those plus the open ones.</summary>
    public (int Done, int Total) Today(DateTime now)
    {
        int done = Items.Count(i => i.Done && i.DoneAt?.Date == now.Date);
        int open = Items.Count(i => !i.Done);
        return (done, done + open);
    }

    public void Remove(Guid id) => Items.RemoveAll(i => i.Id == id);

    /// <summary>Removes every checked-off task. Returns how many went.</summary>
    public int ClearDone() => Items.RemoveAll(i => i.Done);

    /// <summary>Removes every task.</summary>
    public void ClearAll() => Items.Clear();

    /// <summary>Open tasks first, then finished ones, each in your order.</summary>
    public IEnumerable<TodoItem> Ordered() =>
        Items.Where(i => !i.Done).Concat(Items.Where(i => i.Done));
}

public sealed class TodoStore
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public string Path { get; }

    public TodoStore(string path) => Path = path;

    /// <summary>%AppData%\Riko\todo.json</summary>
    public static string DefaultPath => System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Riko", "todo.json");

    public TodoList Load()
    {
        try
        {
            if (!File.Exists(Path)) return new TodoList();
            return JsonSerializer.Deserialize<TodoList>(File.ReadAllText(Path), Options) ?? new TodoList();
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            return new TodoList();
        }
    }

    public void Save(TodoList list)
    {
        string? folder = System.IO.Path.GetDirectoryName(Path);
        if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
        string temp = Path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(list, Options));
        File.Move(temp, Path, overwrite: true);
    }
}
