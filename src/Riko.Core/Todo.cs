namespace Riko.Core;

public sealed class TodoItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Text { get; set; } = "";
    public bool Done { get; set; }
    /// <summary>Important: stays on top.</summary>
    public bool Starred { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    /// <summary>When it was checked off (null while open).</summary>
    public DateTime? DoneAt { get; set; }
    /// <summary>How long you focused on it.</summary>
    public int FocusMinutes { get; set; }

    /// <summary>"50 min focused", or nothing.</summary>
    public string FocusText() => FocusMinutes switch
    {
        <= 0 => "",
        < 60 => $"{FocusMinutes} min focused",
        _ when FocusMinutes % 60 == 0 => $"{FocusMinutes / 60} h focused",
        _ => $"{FocusMinutes / 60} h {FocusMinutes % 60} min focused",
    };
}

/// <summary>
/// The to-do list: add, check off, star, delete, reorder. New tasks come first and starred ones stay on
/// top; inside a group the order of <see cref="Items"/> is the order you see. Saved as todo.json.
/// </summary>
public sealed class TodoList
{
    public const int MaxLength = 200;
    /// <summary>Most tasks one paste can add.</summary>
    public const int MaxPaste = 100;
    /// <summary>Finished tasks tidy themselves up after this many days.</summary>
    public const int KeepDays = 7;

    public List<TodoItem> Items { get; set; } = new();

    /// <summary>Adds a task on top. Empty text is ignored; very long text is cut. Returns the new item, or null.</summary>
    public TodoItem? Add(string text)
    {
        text = Clean(text);
        if (text.Length == 0) return null;
        var item = new TodoItem { Text = text };
        Items.Insert(0, item);
        return item;
    }

    /// <summary>A pasted list: one task per line, in the same order, without "- ", "1. " or "[ ] " in front.</summary>
    public IReadOnlyList<TodoItem> AddLines(string text)
    {
        var added = (text ?? "").Split('\n')
            .Select(line => Clean(BulletPattern.Replace(line.Trim(), "")))
            .Where(line => line.Length > 0)
            .Take(MaxPaste)
            .Select(line => new TodoItem { Text = line })
            .ToList();
        Items.InsertRange(0, added);
        return added;
    }

    private static readonly System.Text.RegularExpressions.Regex BulletPattern =
        new(@"^(?:(?:[-*•–]|\d{1,3}[.)])\s+)?(?:\[[ xX]?\]\s*)?");

    private static string Clean(string? text)
    {
        text = (text ?? "").Trim();
        return text.Length > MaxLength ? text[..MaxLength].TrimEnd() : text;
    }

    /// <summary>Changes the words of a task. Empty text changes nothing.</summary>
    public bool Rename(Guid id, string text)
    {
        text = Clean(text);
        if (text.Length == 0 || Items.Find(i => i.Id == id) is not { } item || item.Text == text) return false;
        item.Text = text;
        return true;
    }

    /// <summary>Star on: it goes to the very top. Star off: it falls back among the others.</summary>
    public void ToggleStar(Guid id)
    {
        if (Items.Find(i => i.Id == id) is not { } item) return;
        item.Starred = !item.Starred;
        if (item.Starred) MoveToTop(id);
    }

    /// <summary>First of its group.</summary>
    public void MoveToTop(Guid id)
    {
        if (Items.Find(i => i.Id == id) is not { } item) return;
        Items.Remove(item);
        Items.Insert(0, item);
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

    /// <summary>
    /// Moves a task to where <paramref name="targetId"/> is (dragging a row onto another). Starred and
    /// normal tasks don't mix.
    /// </summary>
    public void Move(Guid id, Guid targetId)
    {
        if (id == targetId) return;
        int from = Items.FindIndex(i => i.Id == id);
        int to = Items.FindIndex(i => i.Id == targetId);
        if (from < 0 || to < 0) return;
        if (Items[from].Starred != Items[to].Starred) return;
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

    /// <summary>Takes tasks out of the list. Keep the result to bring them back.</summary>
    public Removed Remove(Func<TodoItem, bool> which)
    {
        var taken = Items.Select((item, index) => (index, item)).Where(x => which(x.item)).ToList();
        Items.RemoveAll(i => taken.Exists(t => t.item == i));
        return new Removed(taken);
    }

    /// <summary>Oops: everything goes back to its old place.</summary>
    public void Restore(Removed removed)
    {
        foreach ((int index, TodoItem item) in removed.Tasks)
            if (!Items.Contains(item)) Items.Insert(Math.Min(index, Items.Count), item);
    }

    public sealed record Removed(IReadOnlyList<(int Index, TodoItem Item)> Tasks);

    /// <summary>Tasks finished more than a week ago go away by themselves. True if any did.</summary>
    public bool TidyUp(DateTime now) =>
        Items.RemoveAll(i => i.Done && i.DoneAt is { } done && (now.Date - done.Date).TotalDays > KeepDays) > 0;

    /// <summary>What is still to do: starred first, each group in your order.</summary>
    public IEnumerable<TodoItem> Open() => Items.Where(i => !i.Done).OrderByDescending(i => i.Starred);

    /// <summary>What is finished, the latest first.</summary>
    public IEnumerable<TodoItem> Finished() => Items.Where(i => i.Done).OrderByDescending(i => i.DoneAt);

    /// <summary>"Today", "Yesterday" or "Mon 15 Dec"</summary>
    public static string DayText(DateTime day, DateTime now) =>
        day.Date == now.Date ? "Today" :
        day.Date == now.Date.AddDays(-1) ? "Yesterday" :
        day.ToString("ddd d MMM", System.Globalization.CultureInfo.InvariantCulture);
}

/// <summary>%AppData%\Riko\todo.json</summary>
public sealed class TodoStore : JsonStore<TodoList>
{
    public TodoStore(string path) : base(path) { }
    public static string DefaultPath => InAppData("todo.json");

    protected override void Repair(TodoList list)
    {
        list.Items ??= new();
        list.Items.RemoveAll(i => i is null || string.IsNullOrWhiteSpace(i.Text));
        foreach (TodoItem item in list.Items.Where(i => i.Done)) item.DoneAt ??= DateTime.Now;
    }
}
