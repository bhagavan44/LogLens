using LogLens.Core.Filtering;
using LogLens.Core.Models;

namespace LogLens.Core.Tests;

public class QueryCompletionTests
{
    private static LogEvent Event(params (string Name, object? Value)[] properties)
        => new(0, null, 0, 0, DateTimeOffset.UnixEpoch, LogLevel.Information, "m", null,
            Properties: properties.ToDictionary(p => p.Name, p => p.Value is LogValue v ? v : new LogValue(p.Value)));

    private static QueryVocabulary Vocabulary()
    {
        var http = new LogValue(new Dictionary<string, LogValue> { ["Status"] = new(500) });
        var vocabulary = new QueryVocabulary();
        vocabulary.Add(Event(("SourceContext", "Shop.Payments"), ("Elapsed", 12), ("Http", http), ("Request Id", "a1")));
        vocabulary.Add(Event(("SourceContext", "Shop.Payments"), ("Elapsed", 30)));
        vocabulary.Add(Event(("SourceContext", "Shop.Orders"), ("Note", "it's done")));
        return vocabulary;
    }

    /// <summary>The suggestions at the '|' in <paramref name="marked"/>, or at its end.</summary>
    private static (string Text, int Caret, QueryCompletion Completion) At(string marked, bool structured = false, bool requested = false)
    {
        var caret = marked.IndexOf('|') is var at and >= 0 ? at : marked.Length;
        var text = marked.Replace("|", string.Empty);
        return (text, caret, QueryCompletion.At(text, caret, Vocabulary(), structured, requested));
    }

    private static string[] Texts(string marked, bool structured = false) => [.. At(marked, structured).Completion.Items.Select(i => i.Text)];

    private static string Accept(string marked, string item)
    {
        var (text, _, completion) = At(marked);
        var (result, caret) = completion.Apply(text, completion.Items.Single(i => i.Text == item));
        return result.Insert(caret, "|");
    }

    [Fact]
    public void A_word_being_typed_offers_the_fields_that_start_with_it()
    {
        Assert.Equal(["@l", "@m", "@x", "@t", "@p['Request Id']"], Texts("@"));
        Assert.Equal(["@l", "@m", "@x", "@t", "@mt", "@p['Request Id']"], Texts("@", structured: true));
        Assert.Equal(["SourceContext"], Texts("sou"));
        Assert.Equal(["Elapsed", "exists("], Texts("e"));
        Assert.Equal(["Http", "Http.Status"], Texts("Htt"));
    }

    [Fact]
    public void Nothing_is_offered_for_an_empty_box_until_asked()
    {
        Assert.Empty(Texts(""));
        Assert.Contains("@l", At("", requested: true).Completion.Items.Select(i => i.Text));
    }

    [Theory]
    [InlineData("@l ")]
    [InlineData("Elapsed ")]
    [InlineData("@p['Request Id'] ")]
    public void A_field_is_followed_by_operators(string query) => Assert.Contains("=", Texts(query));

    [Fact]
    public void Operators_suit_the_field()
    {
        Assert.DoesNotContain("like", Texts("@l "));
        Assert.DoesNotContain("in [", Texts("@t "));
        Assert.Equal("contains", Texts("@m ")[0]);
        Assert.Equal(["like"], Texts("@m li"));
        Assert.Contains("like", Texts("@m not "));
        Assert.Equal(["!="], Texts("@l !"));
    }

    [Theory]
    [InlineData("@l =")]
    [InlineData("@l = ")]
    [InlineData("@l >= ")]
    [InlineData("@l in [")]
    [InlineData("@l in ['Error', ")]
    public void Level_names_are_the_values_of_the_level(string query)
        => Assert.Equal(["'Verbose'", "'Debug'", "'Information'", "'Warning'", "'Error'", "'Fatal'"], Texts(query));

    [Fact]
    public void A_property_offers_its_values_most_frequent_first()
    {
        Assert.Equal(["'Shop.Payments'", "'Shop.Orders'"], Texts("SourceContext = "));
        Assert.Equal(["12", "30"], Texts("Elapsed > "));
        Assert.Equal(["500"], Texts("Http.Status = "));
        Assert.Equal(["'it''s done'"], Texts("Note = "));
    }

    [Fact]
    public void A_value_is_found_with_or_without_its_quote()
    {
        Assert.Equal(["'Error'"], Texts("@l = 'Er"));
        Assert.Equal(["'Error'"], Texts("@l = er"));
        Assert.Equal(["'Shop.Orders'"], Texts("SourceContext = 'Shop.O"));
        Assert.Equal(["30"], Texts("Elapsed = 3"));
    }

    [Theory]
    [InlineData("@m = ")]
    [InlineData("@x contains ")]
    [InlineData("@t >= ")]
    [InlineData("Unknown = ")]
    public void Free_text_times_and_unseen_properties_have_no_values(string query) => Assert.Empty(Texts(query));

    [Fact]
    public void A_finished_term_offers_and_or_and_the_closing_parenthesis()
    {
        Assert.Equal(["and", "or"], Texts("@l = 'Error' "));
        Assert.Equal(["and", "or", ")"], Texts("(@l = 'Error' "));
        Assert.Contains("@l", Texts("@l = 'Error' and "));
    }

    [Theory]
    [InlineData("@l = 'Error'")] // no space yet
    [InlineData("@l")] // typed in full
    [InlineData("and ")] // not a query
    [InlineData("@l = 'Error' Elapsed ")]
    [InlineData("@l ! ")]
    [InlineData("'loose")]
    [InlineData("payment ")] // text: no property has that name
    [InlineData("payment not ")]
    [InlineData("payment failed ")]
    public void Nothing_is_offered(string query) => Assert.Empty(Texts(query));

    [Fact]
    public void Text_in_quotes_is_followed_by_and_or() => Assert.Equal(["and", "or"], Texts("'payment failed' "));

    [Fact]
    public void Operators_follow_any_word_while_the_names_are_not_known()
        => Assert.Contains("=", QueryCompletion.At("payment ", 8).Items.Select(i => i.Text));

    [Fact]
    public void Exists_and_odd_names_are_completed_whole()
    {
        Assert.Equal("exists(|", Accept("exi", "exists("));
        Assert.Contains("@x)", Texts("exists("));
        Assert.Equal("exists(Elapsed) |", Accept("exists(Ela", "Elapsed)"));
        Assert.Equal("exists(Elapsed) |", Accept("exists(Ela|)", "Elapsed)"));
        Assert.Equal("@p['Request Id'] |", Accept("Req", "@p['Request Id']"));
        Assert.Equal("@p['Request Id'] |", Accept("@p['Req", "'Request Id']"));
    }

    [Theory]
    [InlineData("@", "@l", "@l |")]
    [InlineData("@l !", "!=", "@l != |")]
    [InlineData("@l=", "'Error'", "@l= 'Error' |")]
    [InlineData("@l in [", "'Error'", "@l in ['Error'|")]
    [InlineData("@m ", "in [", "@m in [|")]
    [InlineData("@l = 'Er|ror'", "'Error'", "@l = 'Error' |")]
    [InlineData("SourceContext = 'Sh|' and Elapsed > 1", "'Shop.Orders'", "SourceContext = 'Shop.Orders' |and Elapsed > 1")]
    [InlineData("@l = 'Er| and @m = 'x'", "'Error'", "@l = 'Error' |and @m = 'x'")]
    [InlineData("Elap|sed > 1", "Elapsed", "Elapsed |> 1")]
    public void Accepting_replaces_the_word_at_the_caret(string query, string item, string expected)
        => Assert.Equal(expected, Accept(query, item));

    [Fact]
    public void Accepted_suggestions_make_a_query_that_compiles()
    {
        var vocabulary = Vocabulary();
        var query = string.Empty;
        foreach (var (typed, item) in new[]
        {
            ("@", "@l"), ("", "in ["), ("", "'Error'"), (" ", "]"), ("", "and"),
            ("Sou", "SourceContext"), ("", "="), ("", "'Shop.Orders'"), ("", "and"), ("Req", "@p['Request Id']"), ("", "="), ("", "'a1'"),
        })
        {
            query += typed;
            var completion = QueryCompletion.At(query, query.Length, vocabulary);
            (query, _) = completion.Apply(query, completion.Items.Single(i => i.Text == item));
        }

        Assert.Equal("@l in ['Error' ] and SourceContext = 'Shop.Orders' and @p['Request Id'] = 'a1' ", query);
        Assert.True(QueryParser.TryParse(query, out _, out var error), error.Message);
    }

    [Fact]
    public void The_vocabulary_is_capped()
    {
        var vocabulary = new QueryVocabulary();
        vocabulary.Add(Event([.. Enumerable.Range(0, QueryVocabulary.MaxNames + 100).Select(i => ("P" + i, (object?)i))]));
        Assert.Equal(QueryVocabulary.MaxNames, vocabulary.Names().Count);

        vocabulary.Clear();
        Assert.Empty(vocabulary.Names());

        for (var i = 0; i < QueryVocabulary.MaxValuesPerName + 20; i++)
        {
            vocabulary.Add(Event(("Id", i)));
        }

        vocabulary.Add(Event(("Id", 7)));
        var values = vocabulary.ValuesOf("Id", 1000);
        Assert.Equal(QueryVocabulary.MaxValuesPerName, values.Count);
        Assert.Equal("7", values[0]); // seen twice
    }

    [Fact]
    public void Values_a_one_line_box_cannot_hold_are_left_out()
    {
        var vocabulary = new QueryVocabulary();
        var list = new LogValue(new List<LogValue> { new(1) });
        vocabulary.Add(Event(("Long", new string('x', QueryVocabulary.MaxValueLength + 1)), ("Lines", "a\nb"), ("Nothing", null), ("List", list)));

        Assert.Equal(["Lines", "List", "Long", "Nothing"], vocabulary.Names());
        Assert.All(vocabulary.Names(), name => Assert.Empty(vocabulary.ValuesOf(name, 10)));
    }
}
