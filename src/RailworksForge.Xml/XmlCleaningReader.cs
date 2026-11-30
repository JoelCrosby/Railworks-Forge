using System.Buffers;

namespace RailworksForge.Xml;

// Game and add-on files contain characters XML forbids, such as NUL, and ampersands that start no reference, such as
// "S&C". A strict parser rejects the whole document over one of them, so they are dropped or escaped as they are read.
internal sealed class XmlCleaningReader(TextReader inner) : TextReader
{
    private const int BlockSize = 8192;

    // Longer than any reference a well-formed file uses, so an ampersand with no ';' within it starts none.
    private const int MaxReferenceLength = 32;

    private const string EscapedAmpersand = "&amp;";

    private static readonly SearchValues<char> HexDigits = SearchValues.Create("0123456789abcdefABCDEF");
    private static readonly SearchValues<char> Digits = SearchValues.Create("0123456789");
    private static readonly SearchValues<char> NeedsCleaning = SearchValues.Create(GetCharactersNeedingCleaning());

    private readonly char[] _input = new char[BlockSize + MaxReferenceLength];
    private int _inputStart;
    private int _inputEnd;
    private bool _isInnerFinished;

    // How much of EscapedAmpersand is written; less than its length while an escape is part way out.
    private int _escapePosition = EscapedAmpersand.Length;

    private int _peeked = -1;

    public override int Peek()
    {
        if (_peeked < 0)
        {
            Span<char> next = stackalloc char[1];

            _peeked = ReadCleaned(next) == 1 ? next[0] : -1;
        }

        return _peeked;
    }

    public override int Read()
    {
        var next = Peek();

        _peeked = -1;

        return next;
    }

    public override int Read(char[] buffer, int index, int count)
    {
        return Read(buffer.AsSpan(index, count));
    }

    public override int Read(Span<char> buffer)
    {
        if (buffer.IsEmpty)
        {
            return 0;
        }

        if (_peeked < 0)
        {
            return ReadCleaned(buffer);
        }

        buffer[0] = (char)_peeked;
        _peeked = -1;

        return 1 + ReadCleaned(buffer[1..]);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            inner.Dispose();
        }

        base.Dispose(disposing);
    }

    // Clean runs are copied straight into the caller's buffer; only an ampersand or forbidden character stops one.
    private int ReadCleaned(Span<char> buffer)
    {
        var written = 0;

        while (written < buffer.Length)
        {
            var isEscaping = _escapePosition < EscapedAmpersand.Length;

            if (isEscaping)
            {
                var copiedEscape = CopyAvailable(EscapedAmpersand.AsSpan(_escapePosition), buffer[written..]);

                written += copiedEscape;
                _escapePosition += copiedEscape;
                continue;
            }

            if (_inputStart == _inputEnd)
            {
                if (_isInnerFinished)
                {
                    break;
                }

                FillInput();
                continue;
            }

            ReadOnlySpan<char> pending = _input.AsSpan(_inputStart, _inputEnd - _inputStart);
            var specialIndex = pending.IndexOfAny(NeedsCleaning);
            var cleanLength = specialIndex < 0 ? pending.Length : specialIndex;

            if (cleanLength > 0)
            {
                var copied = CopyAvailable(pending[..cleanLength], buffer[written..]);

                written += copied;
                _inputStart += copied;
                continue;
            }

            if (_input[_inputStart] is not '&')
            {
                _inputStart++;
                continue;
            }

            var reference = MatchReference(_inputStart);

            if (reference is ReferenceMatch.NeedsMoreInput)
            {
                FillInput();
                continue;
            }

            buffer[written++] = '&';
            _inputStart++;

            if (reference is ReferenceMatch.NotReference)
            {
                _escapePosition = 1;
            }
        }

        return written;
    }

    private static int CopyAvailable(ReadOnlySpan<char> source, Span<char> destination)
    {
        var count = Math.Min(source.Length, destination.Length);

        source[..count].CopyTo(destination);

        return count;
    }

    private void FillInput()
    {
        var remaining = _inputEnd - _inputStart;
        ReadOnlySpan<char> unread = _input.AsSpan(_inputStart, remaining);

        unread.CopyTo(_input);
        _inputStart = 0;
        _inputEnd = remaining;

        while (!_isInnerFinished && _inputEnd < _input.Length)
        {
            var read = inner.Read(_input.AsSpan(_inputEnd));

            _isInnerFinished = read == 0;
            _inputEnd += read;
        }
    }

    private ReferenceMatch MatchReference(int ampersand)
    {
        var limit = Math.Min(_inputEnd, ampersand + MaxReferenceLength);
        ReadOnlySpan<char> window = _input.AsSpan(ampersand + 1, limit - ampersand - 1);
        var semicolon = window.IndexOf(';');

        if (semicolon >= 0)
        {
            return IsReferenceName(window[..semicolon]) ? ReferenceMatch.Reference : ReferenceMatch.NotReference;
        }

        var couldEndInNextBlock = !_isInnerFinished && limit == _inputEnd;

        return couldEndInNextBlock ? ReferenceMatch.NeedsMoreInput : ReferenceMatch.NotReference;
    }

    // Only the predefined entities and character references; the files declare no others.
    private static bool IsReferenceName(ReadOnlySpan<char> name)
    {
        var isPredefined = name is "amp" or "lt" or "gt" or "quot" or "apos";
        var isHexReference = name.StartsWith("#x") && name.Length > 2 && !name[2..].ContainsAnyExcept(HexDigits);
        var isDecimalReference = name.StartsWith("#") && name.Length > 1 && !name[1..].ContainsAnyExcept(Digits);

        return isPredefined || isHexReference || isDecimalReference;
    }

    private static string GetCharactersNeedingCleaning()
    {
        var allCharacters = Enumerable.Range(char.MinValue, char.MaxValue + 1).Select(code => (char)code);
        var forbidden = allCharacters.Where(character => !IsXmlCharacter(character));

        return new string(forbidden.Append('&').ToArray());
    }

    // Surrogates pass through, since a pair encodes a character outside the basic plane, which XML allows.
    private static bool IsXmlCharacter(char character)
    {
        return character is '\t' or '\n' or '\r'
            or >= (char)0x20 and <= (char)0xFFFD;
    }

    private enum ReferenceMatch
    {
        Reference,
        NotReference,
        NeedsMoreInput,
    }
}
