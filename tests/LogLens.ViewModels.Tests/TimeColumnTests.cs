using LogLens.Core.Formats;
using LogLens.Core.Models;
using LogLens.Core.Streaming;

namespace LogLens.ViewModels.Tests;

/// <summary>When a tab's Time column shows only the time, as events arrive (FR-G5).</summary>
public class TimeColumnViewModelTests
{
    private static readonly string Path = OsPath(@"C:\logs\log20261113.txt");

    private static readonly DateOnly Friday = new(2026, 11, 13);

    private readonly ILogParser _parser = LogFormats.SerilogText.CreateParser(Path);

    private long _bytes;

    private static string At(string time, string message = "hello") => $"2026-11-{time} +05:30 [INF] {message}\n";

    private void Send(LogViewModel vm, string text)
    {
        _bytes += text.Length;
        vm.HandleBatch(new ChunkBatch(text, _parser.Append(text), _bytes, _bytes, false, Path, "UTF-8"));
    }

    [Fact]
    public void A_log_on_one_day_shows_the_time_only_until_tailing_passes_midnight()
    {
        var vm = new LogViewModel(new LogDocument(Path, LogFormats.SerilogText));
        var changes = new List<string?>();
        vm.PropertyChanged += (_, e) => changes.Add(e.PropertyName);
        Assert.Null(vm.ColumnDay);

        Send(vm, At("13 23:59:58.000"));

        Assert.Equal(Friday, vm.ColumnDay);
        Assert.Equal("23:59:58.000", vm.ColumnTimeDisplay.Time(vm.Events[0]));
        Assert.Contains(nameof(LogViewModel.ColumnTimeDisplay), changes);

        changes.Clear();
        Send(vm, At("14 00:00:01.000"));

        Assert.Null(vm.ColumnDay);
        Assert.Equal("2026-11-13 23:59:58.000", vm.ColumnTimeDisplay.Time(vm.Events[0]));
        Assert.Contains(nameof(LogViewModel.ColumnTimeDisplay), changes);
    }

    [Fact]
    public void Copy_keeps_the_whole_timestamp()
    {
        var vm = new LogViewModel(TestSupport.Document());

        Assert.Equal(Friday, vm.ColumnDay);
        Assert.StartsWith("2026-11-13 08:00:00.012\t", vm.BuildCopyText([vm.Events[0]], raw: false));
    }

    [Fact]
    public void A_log_on_several_days_keeps_full_timestamps()
    {
        var vm = new LogViewModel(TestSupport.Document(At("13 08:00:00.000") + At("14 08:00:00.000")));

        Assert.Null(vm.ColumnDay);
        Assert.Same(vm.TimeDisplay, vm.ColumnTimeDisplay);
    }

    [Fact]
    public void A_format_the_user_picked_is_kept()
    {
        var vm = new LogViewModel(TestSupport.Document());

        vm.SetTimeDisplay(new TimeDisplay(TimestampZone.AsLogged, "HH:mm"));
        Assert.Null(vm.ColumnDay);
        Assert.Equal("HH:mm", vm.ColumnTimeDisplay.Format);

        vm.SetTimeDisplay(TimeDisplay.Default);
        Assert.Equal(Friday, vm.ColumnDay);
    }

    [Fact]
    public void Another_zone_can_split_or_join_the_days()
    {
        // 05:00 and 06:00 at +05:30 are either side of midnight in UTC.
        var vm = new LogViewModel(TestSupport.Document(At("13 05:00:00.000") + At("13 06:00:00.000")));
        Assert.Equal(Friday, vm.ColumnDay);

        vm.SetTimeDisplay(new TimeDisplay(TimestampZone.Utc));

        Assert.Null(vm.ColumnDay);
    }

    [Fact]
    public void A_file_read_again_starts_over()
    {
        var vm = new LogViewModel(new LogDocument(Path, LogFormats.SerilogText));
        Send(vm, At("13 08:00:00.000") + At("14 08:00:00.000"));

        vm.HandleBatch(new ResetBatch("truncated"));

        Assert.Null(vm.ColumnDay);
    }
}
