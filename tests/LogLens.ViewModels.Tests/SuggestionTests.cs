using System.Text.Json;
using LogLens.Core.Formats;
using LogLens.Core.Models;

namespace LogLens.ViewModels.Tests;

public class SuggestionTests
{
    private static string Clef(int n, string property, object value)
        => JsonSerializer.Serialize(new Dictionary<string, object> { ["@t"] = "2026-11-13T08:00:00Z", ["@m"] = "event " + n, [property] = value }) + "\n";

    private static string[] Texts(LogViewModel log) => [.. log.Suggestions.Select(s => s.Text)];

    private static async Task<(LogViewModel Log, FakeStream Stream, Task Run)> Load(string text)
    {
        var stream = new FakeStream(OsPath(@"C:\logs\app.clef"), LogFormats.Clef);
        var log = new LogViewModel(new LogDocument(stream.Path, LogFormats.Clef));
        var run = log.RunAsync(stream);
        stream.Load(text);
        await Eventually.True(() => !log.IsLoading, "the load to finish");
        return (log, stream, run);
    }

    // The stream is read to its end before the test body returns: nothing is left to run on the UI thread afterwards.
    private static async Task Close(LogViewModel log, FakeStream stream, Task run)
    {
        stream.End();
        await run;
        log.Dispose();
    }

    [Fact]
    public Task Property_names_and_values_come_from_the_log() => UiThread.Run(async () =>
    {
        var (log, stream, run) = await Load(Clef(1, "OrderId", 42) + Clef(2, "Area", "checkout"));
        log.PrepareSuggestions();
        await log.WhenSettledAsync();

        log.Suggest("Ar", 2);
        Assert.Equal(["Area"], Texts(log));
        log.Suggest("Area = ", 7);
        Assert.Equal(["'checkout'"], Texts(log));
        await Close(log, stream, run);
    });

    [Fact]
    public Task A_large_log_is_read_in_slices_and_the_open_list_catches_up() => UiThread.Run(async () =>
    {
        var text = string.Concat(Enumerable.Range(0, 45_000).Select(i => Clef(i, i == 44_999 ? "Late" : "Early", i % 3)));
        var (log, stream, run) = await Load(text);
        log.PrepareSuggestions();
        log.Suggest("a", 1);
        log.Suggest("", 0, requested: true);
        await log.WhenSettledAsync();

        Assert.Contains("Late", Texts(log));
        await Close(log, stream, run);
    });

    [Fact]
    public Task A_tail_adds_names_and_a_reset_forgets_them() => UiThread.Run(async () =>
    {
        var (log, stream, run) = await Load(Clef(1, "Before", 1));
        log.PrepareSuggestions();

        stream.Write(Clef(2, "Tailed", 2));
        await Eventually.True(() => log.Document.Events.Count == 2, "the new event");
        log.Suggest("Tai", 3);
        Assert.Equal(["Tailed"], Texts(log));

        stream.Reset();
        stream.Load(Clef(3, "After", 3));
        await Eventually.True(() => log.Document.Events.Count == 1 && !log.IsLoading, "the file to be read again");
        log.Suggest("Tai", 3);
        Assert.False(log.HasSuggestions);
        log.Suggest("Aft", 3);
        Assert.Equal(["After"], Texts(log));
        await Close(log, stream, run);
    });

    [Fact]
    public Task The_highlight_starts_nowhere_and_accepting_writes_the_query() => UiThread.Run(async () =>
    {
        var (log, stream, run) = await Load(Clef(1, "Area", "checkout"));
        log.Suggest("@l ", 3);
        Assert.True(log.HasSuggestions);
        Assert.Equal(-1, log.SuggestionIndex);
        Assert.Null(log.AcceptSuggestion());

        log.MoveSuggestion(-1);
        Assert.Equal(log.Suggestions.Count - 1, log.SuggestionIndex);
        log.MoveSuggestion(1);
        Assert.Equal(0, log.SuggestionIndex);
        log.MoveSuggestion(-1);
        Assert.Equal(-1, log.SuggestionIndex);
        log.MoveSuggestion(1);

        Assert.Equal("@l = ".Length, log.AcceptSuggestion());
        Assert.Equal("@l = ", log.QueryText);
        Assert.False(log.HasSuggestions);
        await Close(log, stream, run);
    });

    [Fact]
    public Task The_highlight_follows_its_line_while_typing_and_closing_clears_it() => UiThread.Run(async () =>
    {
        var (log, stream, run) = await Load(Clef(1, "Area", "checkout"));
        log.Suggest("@l = ", 5);
        log.MoveSuggestion(-1); // 'Fatal'
        log.Suggest("@l = 'F", 7);
        Assert.Equal("'Fatal'", log.Suggestions[log.SuggestionIndex].Text);

        Assert.True(log.CloseSuggestions());
        Assert.False(log.CloseSuggestions());
        Assert.Empty(log.Suggestions);
        Assert.Equal(-1, log.SuggestionIndex);
        await Close(log, stream, run);
    });
}
