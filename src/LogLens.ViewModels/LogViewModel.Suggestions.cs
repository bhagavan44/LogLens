using CommunityToolkit.Mvvm.ComponentModel;
using LogLens.Core.Filtering;
using LogLens.Core.Models;

namespace LogLens.ViewModels;

/// <summary>
/// The query bar's suggestions (FR-S4): the list shown while typing, the highlighted line, and the property names and values it offers.
/// </summary>
/// <remarks>
/// Nothing is read until the query bar is first used. Then a large log is read on a background thread in slices, so a tail is never held up
/// for long, and afterwards only the events that arrive are read.
/// </remarks>
public sealed partial class LogViewModel
{
    private const int VocabularySlice = 20_000;

    /// <summary>Up to this many new events are read at once on the calling thread: a tail's batch is not worth a background pass.</summary>
    private const int VocabularyInline = 2_000;

    private QueryVocabulary? _vocabulary;
    private int _vocabularyRead; // events [0, this) are in it
    private bool _readingVocabulary;
    private Task _lastVocabularyRead = Task.CompletedTask;
    private bool _disposed;
    private QueryCompletion? _completion;
    private (string Text, int Caret, bool Requested)? _suggestedAt;

    /// <summary>What can be typed next; empty while the list is closed.</summary>
    public IReadOnlyList<QuerySuggestion> Suggestions => _completion?.Items ?? [];

    public bool HasSuggestions => Suggestions.Count > 0;

    /// <summary>The highlighted line, or -1. Nothing is highlighted until the user moves to a line, so Enter still applies the query.</summary>
    [ObservableProperty]
    public partial int SuggestionIndex { get; set; } = -1;

    /// <summary>The query bar is about to be used: start reading the property names and values.</summary>
    public void PrepareSuggestions()
    {
        _vocabulary ??= new QueryVocabulary();
        ReadVocabulary();
    }

    /// <summary>Lists what can follow at <paramref name="caret"/> of <paramref name="text"/>.</summary>
    /// <param name="requested">The list was asked for (Down), so an empty query box gets one too.</param>
    public void Suggest(string text, int caret, bool requested = false)
    {
        ArgumentNullException.ThrowIfNull(text);
        _suggestedAt = (text, caret, requested);
        var next = QueryCompletion.At(text, caret, _vocabulary, HasStructuredFields, requested);
        Show(next.Items.Count > 0 ? next : null);
    }

    /// <summary>Moves the highlight down (<paramref name="step"/> 1) or up (-1); up from the first line leaves none highlighted.</summary>
    public void MoveSuggestion(int step)
    {
        var count = Suggestions.Count;
        if (count == 0)
        {
            return;
        }

        SuggestionIndex = step > 0
            ? (SuggestionIndex + 1) % count
            : SuggestionIndex switch { -1 => count - 1, var i => i - 1 };
    }

    /// <summary>Writes the highlighted line, or line <paramref name="index"/>, into the query.</summary>
    /// <returns>Where the caret goes, or null when there was nothing to accept.</returns>
    public int? AcceptSuggestion(int? index = null)
    {
        var chosen = index ?? SuggestionIndex;
        if (_completion is null || _suggestedAt is not { } at || chosen < 0 || chosen >= _completion.Items.Count)
        {
            return null;
        }

        var (text, caret) = _completion.Apply(at.Text, _completion.Items[chosen]);
        CloseSuggestions();
        QueryText = text;
        return caret;
    }

    /// <returns>Whether the list was open.</returns>
    public bool CloseSuggestions()
    {
        _suggestedAt = null;
        var open = HasSuggestions;
        Show(null);
        return open;
    }

    private void Show(QueryCompletion? next)
    {
        var before = Suggestions;
        var highlighted = SuggestionIndex >= 0 && SuggestionIndex < before.Count ? before[SuggestionIndex] : null;
        _completion = next;

        if (before.SequenceEqual(Suggestions))
        {
            return; // the same lines: keep the highlight and leave the list alone
        }

        SuggestionIndex = -1;
        OnPropertyChanged(nameof(Suggestions));
        OnPropertyChanged(nameof(HasSuggestions));
        if (highlighted is not null)
        {
            SuggestionIndex = Suggestions.TakeWhile(s => s != highlighted).Count() is var at && at < Suggestions.Count ? at : -1;
        }
    }

    /// <summary>Reads the events the vocabulary doesn't hold yet; does nothing until it is wanted.</summary>
    private void ReadVocabulary()
    {
        if (_vocabulary is not { } vocabulary || _readingVocabulary)
        {
            return;
        }

        var events = Document.Events;
        if (events.Count - _vocabularyRead <= VocabularyInline)
        {
            for (; _vocabularyRead < events.Count; _vocabularyRead++)
            {
                vocabulary.Add(events[_vocabularyRead]);
            }

            return;
        }

        _lastVocabularyRead = ReadVocabularyAsync(vocabulary);
    }

    private async Task ReadVocabularyAsync(QueryVocabulary vocabulary)
    {
        _readingVocabulary = true;
        try
        {
            var events = Document.Events;
            while (_vocabularyRead < events.Count && !_disposed)
            {
                var from = _vocabularyRead;
                var to = Math.Min(events.Count, from + VocabularySlice);
                BeginPass(); // the document must not change under the worker
                try
                {
                    await Task.Run(() =>
                    {
                        for (var i = from; i < to; i++)
                        {
                            vocabulary.Add(events[i]);
                        }
                    });
                    _vocabularyRead = to; // before the held batches run: they may replace some of these events
                }
                finally
                {
                    EndPass();
                }
            }
        }
        finally
        {
            _readingVocabulary = false;
        }

        // Names that arrived while the list was open belong in it.
        if (HasSuggestions && _suggestedAt is { } at)
        {
            Suggest(at.Text, at.Caret, at.Requested);
        }
    }

    /// <summary>The events from <paramref name="firstChanged"/> on are new or were replaced.</summary>
    private void UpdateVocabulary(int firstChanged)
    {
        _vocabularyRead = Math.Min(_vocabularyRead, firstChanged);
        ReadVocabulary();
    }

    private void ResetVocabulary()
    {
        _vocabulary?.Clear();
        _vocabularyRead = 0;
    }
}
