using System.Text;
using LogLens.Core.Formats;

namespace LogLens.Infrastructure.Loading;

/// <summary>FR-F6: how a log's bytes are decoded.</summary>
internal static class TextEncodings
{
    /// <summary>How much of the start of a file is looked at.</summary>
    public const int HeadBytes = 256;

    /// <summary>
    /// How to read a file that starts with <paramref name="head"/>: with <paramref name="chosen"/>, skipping its own byte-order mark, or when
    /// that is null with the encoding detected.
    /// </summary>
    public static (Encoding Encoding, int PreambleLength, string Name) For(ReadOnlySpan<byte> head, LogEncoding? chosen)
    {
        var detected = Detect(head);
        return chosen is null || (detected.PreambleLength > 0 && detected.Encoding.CodePage == chosen.Encoding.CodePage)
            ? detected
            : (chosen.Encoding, 0, chosen.DisplayName);
    }

    /// <summary>
    /// UTF-8 (with or without BOM) by default, UTF-16 when its BOM or its zero bytes say so. Invalid UTF-8 bytes decode to U+FFFD rather than
    /// failing: a damaged byte must never stop a log from opening or a tail from following it.
    /// </summary>
    public static (Encoding Encoding, int PreambleLength, string Name) Detect(ReadOnlySpan<byte> head)
    {
        var (utf16Little, utf16Big) = (LogEncodings.Utf16LittleEndian, LogEncodings.Utf16BigEndian);
        if (head.StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF]))
        {
            return (LogEncodings.Utf8.Encoding, 3, "UTF-8 with BOM");
        }

        if (head.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xFE]))
        {
            return (utf16Little.Encoding, 2, utf16Little.DisplayName);
        }

        if (head.StartsWith((ReadOnlySpan<byte>)[0xFE, 0xFF]))
        {
            return (utf16Big.Encoding, 2, utf16Big.DisplayName);
        }

        // The timestamps, levels and punctuation of a log are ASCII, which UTF-16 writes with a zero in every other byte: the second of each
        // pair in little endian, the first in big endian. UTF-8 text has no zeros, and a damaged file has runs of them, in both places.
        var pairs = head.Length / 2;
        var (first, second) = (0, 0);
        for (var i = 0; i < pairs; i++)
        {
            first += head[2 * i] == 0 ? 1 : 0;
            second += head[(2 * i) + 1] == 0 ? 1 : 0;
        }

        return pairs >= 2 && second * 4 >= pairs && first * 10 <= second ? (utf16Little.Encoding, 0, utf16Little.DisplayName)
            : pairs >= 2 && first * 4 >= pairs && second * 10 <= first ? (utf16Big.Encoding, 0, utf16Big.DisplayName)
            : (LogEncodings.Utf8.Encoding, 0, LogEncodings.Utf8.DisplayName);
    }
}

/// <summary>Replaces bytes that are not valid text with U+FFFD, as decoders do by default, and remembers that there were some.</summary>
internal sealed class InvalidBytes : DecoderFallback
{
    public bool Found { get; private set; }

    public override int MaxCharCount => 1;

    public override DecoderFallbackBuffer CreateFallbackBuffer() => new Replacement(this);

    private sealed class Replacement(InvalidBytes owner) : DecoderFallbackBuffer
    {
        private int _remaining;

        public override int Remaining => _remaining;

        public override bool Fallback(byte[] bytesUnknown, int index)
        {
            owner.Found = true;
            _remaining = 1;
            return true;
        }

        public override char GetNextChar() => _remaining-- > 0 ? '\uFFFD' : End();

        public override bool MovePrevious()
        {
            if (_remaining == 1)
            {
                return false;
            }

            _remaining = 1;
            return true;
        }

        public override void Reset() => _remaining = 0;

        private char End()
        {
            _remaining = 0;
            return '\0';
        }
    }
}
