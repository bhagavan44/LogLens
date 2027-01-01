using System.Runtime.CompilerServices;
using System.Threading.Channels;
using LogLens.Core.Formats;
using LogLens.Core.Merging;
using LogLens.Core.Models;
using LogLens.Core.Remote;
using LogLens.Core.Streaming;

namespace LogLens.Infrastructure.Loading;

/// <summary>
/// A merged view of several log files (FR-O4): reads every file (a few at a time), merges their events by time and delivers the result as one
/// batch. Each file keeps its own reader, parser and position for refresh and tail.
/// </summary>
public sealed class MergedLogStream : ILogStream
{
    private const int MaxParallelFiles = 4;

    private readonly IReadOnlyList<string> _paths;
    private readonly FileLogStream[] _streams;
    private readonly CancellationTokenSource _stop = new();

    /// <param name="paths">The files, in the order ties are broken; duplicates are ignored.</param>
    /// <param name="format">The format of every file; null detects each file's format among the built-in ones (FR-F1).</param>
    /// <param name="fileSystemFor">Where each file is read from (its SSH host for an <c>sftp://</c> file); the local file system when null.</param>
    /// <param name="encoding">The encoding of every file; null detects each file's encoding (FR-F6).</param>
    /// <param name="options">Read and polling settings shared by the sources.</param>
    public MergedLogStream(
        IReadOnlyList<string> paths,
        ILogFormat? format = null,
        Func<string, ILogFileSystem>? fileSystemFor = null,
        LogEncoding? encoding = null,
        StreamOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(paths);
        fileSystemFor ??= (_ => LocalLogFileSystem.Instance);
        _paths = paths.Where(p => !string.IsNullOrWhiteSpace(p)).Select(RemoteLocation.Normalise).Distinct(RemoteLocation.FilePathComparer).ToList();
        if (_paths.Count == 0)
        {
            throw new ArgumentException("Choose at least one file to merge.", nameof(paths));
        }

        Format = format ?? LogFormats.Detect;
        var pathsInView = new HashSet<string>(_paths, RemoteLocation.FilePathComparer);
        var settings = (options ?? new StreamOptions()) with
        {
            Format = Format,
            // Every source keeps its read buffer while idle.
            ChunkBytes = Math.Min(options?.ChunkBytes ?? int.MaxValue, 256 * 1024),
            Encoding = encoding,
            CompleteAtEndOfInitialLoad = false,
            // Two readers of the same rolling set may discover the same successor at once.
            CanFollowFile = path =>
            {
                lock (pathsInView)
                {
                    return pathsInView.Add(path);
                }
            },
        };
        _streams = _paths.Select(path =>
        {
            var fs = fileSystemFor(path);
            return new FileLogStream(path, fs is LocalLogFileSystem ? settings : settings.ForRemote(), fs);
        }).ToArray();
    }

    public ILogFormat Format { get; }

    public IReadOnlyList<string> Paths => _paths;

    public bool Follow
    {
        get => _streams[0].Follow;
        set => Array.ForEach(_streams, stream => stream.Follow = value);
    }

    public bool FollowRolled
    {
        get => _streams[0].FollowRolled;
        set => Array.ForEach(_streams, stream => stream.FollowRolled = value);
    }

    public void Refresh() => Array.ForEach(_streams, stream => stream.Refresh());

    public async IAsyncEnumerable<StreamBatch> ReadAsync([EnumeratorCancellation] CancellationToken cancellationToken)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _stop.Token);
        var output = Channel.CreateBounded<StreamBatch>(2);
        var worker = Task.Run(() => MergeAsync(output.Writer, linked.Token));
        try
        {
            await foreach (var batch in output.Reader.ReadAllAsync(linked.Token))
            {
                yield return batch;
            }
        }
        finally
        {
            linked.Cancel();
            await worker.ConfigureAwait(false);
        }
    }

    private async Task MergeAsync(ChannelWriter<StreamBatch> output, CancellationToken token)
    {
        using var gate = new SemaphoreSlim(MaxParallelFiles);
        using var readers = CancellationTokenSource.CreateLinkedTokenSource(token);
        var input = Channel.CreateBounded<(int Index, StreamBatch Batch)>(8);
        var tasks = Enumerable.Range(0, _streams.Length).Select(ReadSourceAsync).ToArray();
        try
        {
            var documents = _paths.Select(path => new LogDocument(path, Format)).ToArray();
            var ready = new bool[documents.Length];
            var states = new StatusBatch?[documents.Length];
            StatusBatch? reported = null;
            var initial = true;
            while (await input.Reader.WaitToReadAsync(token))
            {
                // Group simultaneous writes (including F5 on several files) into one publication.
                if (!initial)
                {
                    await Task.Delay(75, token);
                }

                var changed = false;
                for (var n = 0; n < 64 && input.Reader.TryRead(out var item); n++)
                {
                    token.ThrowIfCancellationRequested();
                    var (i, batch) = item;
                    var document = documents[i];
                    switch (batch)
                    {
                        case ChunkBatch chunk:
                            document.Text.Append(chunk.Text);
                            document.Apply(chunk.Delta);
                            document.EncodingName = chunk.EncodingName;
                            document.HasInvalidText |= chunk.HasInvalidText;
                            document.FileSizeBytes = chunk.FileLength;
                            document.Format = chunk.Format ?? document.Format;
                            ready[i] |= chunk.InitialLoadComplete;
                            changed = true;
                            break;
                        case ResetBatch:
                            document.Clear();
                            ready[i] = !initial;
                            changed = true;
                            break;
                        case SwitchedBatch switched:
                            document.BeginFile(switched.FilePath);
                            break;
                        case StatusBatch status:
                            states[i] = status;
                            break;
                    }
                }

                var problem = states.FirstOrDefault(s => s?.State == StreamState.Reconnecting)
                    ?? states.FirstOrDefault(s => s?.State == StreamState.WaitingForFile);
                if (problem != reported)
                {
                    reported = problem;
                    await output.WriteAsync(problem ?? new StatusBatch(Follow ? StreamState.Following : StreamState.Idle), token);
                }

                if (changed && ready.All(done => done))
                {
                    var merged = LogMerger.Merge(documents, token);
                    var bytes = documents.Sum(d => d.FileSizeBytes);
                    var encodings = documents.Select(d => d.EncodingName).Where(n => n.Length > 0).Distinct(StringComparer.Ordinal);
                    await output.WriteAsync(new ChunkBatch(merged.Text, new ParseDelta(0, merged.Events), bytes, bytes,
                        initial, _paths[^1], string.Join(" / ", encodings), merged.Files, LogFormats.Combine(documents.Select(d => d.Format)),
                        documents.Any(d => d.HasInvalidText)) { MergeSources = _paths }, token);
                    initial = false;
                }
            }
        }
        catch (Exception ex)
        {
            output.TryComplete(ex);
        }
        finally
        {
            readers.Cancel();
            await Task.WhenAll(tasks);
            output.TryComplete();
        }

        async Task ReadSourceAsync(int index)
        {
            var ct = readers.Token;
            var loading = true;
            try
            {
                await gate.WaitAsync(ct);
                await foreach (var batch in _streams[index].ReadAsync(ct))
                {
                    if (loading && batch is StatusBatch { State: StreamState.Reconnecting } offline)
                    {
                        throw new RemoteUnavailableException(offline.Message ?? "The host is unavailable.");
                    }

                    if (loading && batch is ChunkBatch { InitialLoadComplete: true })
                    {
                        gate.Release();
                        loading = false;
                    }

                    await input.Writer.WriteAsync((index, batch), ct);
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
            }
            catch (Exception ex)
            {
                input.Writer.TryComplete(ex is IOException or UnauthorizedAccessException or System.Security.SecurityException or NotSupportedException
                    ? new MergeSourceException(_paths[index], ex) : ex);
            }
        }
    }

    public ValueTask DisposeAsync()
    {
        _stop.Cancel();
        return ValueTask.CompletedTask;
    }
}
