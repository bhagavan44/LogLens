using LogLens.Core.Formats;
using LogLens.Core.Models;
using LogLens.Core.Streaming;

namespace LogLens.ViewModels.Tests;

/// <summary>The colour cues next to the text: the tail state (<see cref="TailTone"/>) and the level of the selected event.</summary>
public class TailToneTests
{
    private static readonly string Path = OsPath(@"C:\logs\log20261113.txt");

    private static LogViewModel Loaded()
    {
        var vm = new LogViewModel(new LogDocument(Path, LogFormats.SerilogText));
        var parser = LogFormats.SerilogText.CreateParser(Path);
        var text = TestSupport.Lines(0, 1);
        vm.HandleBatch(new ChunkBatch(text, parser.Append(text), text.Length, text.Length, true, Path, "UTF-8"));
        return vm;
    }

    [Fact]
    public void Tail_is_toneless_until_followed_then_green_and_amber_when_held_back()
    {
        var vm = Loaded();
        Assert.Equal(TailTone.None, vm.TailTone);

        vm.IsFollowing = true;
        Assert.Equal(TailTone.Live, vm.TailTone);

        vm.IsPaused = true;
        Assert.Equal(TailTone.Attention, vm.TailTone);

        vm.IsPaused = false;
        Assert.Equal(TailTone.Live, vm.TailTone);
    }

    [Fact]
    public void Waiting_for_the_file_and_reconnecting_ask_for_attention()
    {
        var vm = Loaded();
        vm.IsFollowing = true;

        vm.HandleBatch(new StatusBatch(StreamState.WaitingForFile));
        Assert.Equal(TailTone.Attention, vm.TailTone);

        vm.HandleBatch(new StatusBatch(StreamState.Reconnecting, "Lost the connection."));
        Assert.Equal(TailTone.Attention, vm.TailTone);

        vm.HandleBatch(new StatusBatch(StreamState.Following));
        Assert.Equal(TailTone.Live, vm.TailTone);
    }

    [Fact]
    public void The_tone_is_announced_with_the_status_text()
    {
        var vm = Loaded();
        var changed = new List<string?>();
        vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        vm.IsFollowing = true;

        Assert.Contains(nameof(LogViewModel.TailStatus), changed);
        Assert.Contains(nameof(LogViewModel.TailTone), changed);
    }

    [Fact]
    public void Selected_level_follows_the_active_event_and_is_unknown_without_one()
    {
        var vm = Loaded();
        Assert.Equal(LogLevel.Unknown, vm.SelectedLevel);
        var changed = new List<string?>();
        vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        vm.SelectedEvent = vm.Events[0];

        Assert.Equal(LogLevel.Information, vm.SelectedLevel);
        Assert.Contains(nameof(LogViewModel.SelectedLevel), changed);
    }
}
