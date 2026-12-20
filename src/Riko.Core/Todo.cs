using System.Text.Json;

namespace Riko.Core;

public sealed class TodoItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Text { get; set; } = "";
    public bool Done { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

/// <summary>The to-do list: add, check off, delete. Saved as todo.json next to settings.json.</summary>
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

    public void Toggle(Guid id)
    {
        var item = Items.Find(i => i.Id == id);
        if (item is not null) item.Done = !item.Done;
    }

    public void Remove(Guid id) => Items.RemoveAll(i => i.Id == id);

    /// <summary>Open tasks first (oldest first), then finished ones.</summary>
    public IEnumerable<TodoItem> Ordered() =>
        Items.Where(i => !i.Done).OrderBy(i => i.CreatedAt)
             .Concat(Items.Where(i => i.Done).OrderBy(i => i.CreatedAt));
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
