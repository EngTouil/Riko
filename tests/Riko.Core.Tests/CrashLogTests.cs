using Riko.Core;

namespace Riko.Core.Tests;

public sealed class CrashLogTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "riko-crash-" + Guid.NewGuid());
    private string File_ => CrashLog.PathIn(_folder);
    public void Dispose() { if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true); }

    private static readonly DateTime Now = new(2026, 12, 27, 17, 5, 9);

    private static Exception Thrown(string message)
    {
        try
        {
            try { throw new IOException(message); }
            catch (IOException e) { throw new InvalidOperationException("Task '" + message + "' failed", e); }
        }
        catch (InvalidOperationException e) { return e; }
    }

    [Fact]
    public void TheNote_SaysWhere_ButNeverWhat()
    {
        string note = CrashLog.Note(Thrown(@"C:\Users\sam\secret homework for Sam"), "1.8.1", "10.0.22631", Now);
        Assert.StartsWith("2026-12-27 17:05:09  Riko 1.8.1  Windows 10.0.22631\nSystem.InvalidOperationException (0x", note);
        Assert.Contains("because of System.IO.IOException (0x", note);
        Assert.Contains("Riko.Core.Tests.CrashLogTests.Thrown", note);
        foreach (string secret in new[] { "secret", "homework", "Sam", "sam", "Users", "\\", "/", "Task '", "failed" }) Assert.DoesNotContain(secret, note);
    }

    [Fact]
    public void AnErrorThatWasNeverThrown_IsFineToo() =>
        Assert.Contains("System.Exception", CrashLog.Note(new Exception("secret"), "1.8.1", "10.0", Now));

    [Fact]
    public void OnlyTheNewestNotes_AreKept()
    {
        for (int i = 0; i < CrashLog.Kept + 15; i++) CrashLog.Add(File_, $"note {i}\n");
        string all = File.ReadAllText(File_);
        Assert.DoesNotContain("note 14\n", all);
        Assert.Contains("note 15\n", all);
        Assert.EndsWith("note 34\n", all);
    }

    [Fact]
    public void AFolderThatCantBeWritten_IsNoSecondCrash()
    {
        Directory.CreateDirectory(File_);      // a folder with the name of the file
        CrashLog.Add(File_, "note");
    }

    [Fact]
    public void HeComesBackOnce()
    {
        Assert.True(CrashRule.ComesBack([]));
        Assert.True(CrashRule.ComesBack(["--surprises"]));
        Assert.False(CrashRule.ComesBack([CrashRule.AfterCrash]));
    }
}
