using System.Text;

namespace Balancer.Core.Steam;

/// <summary>One key of Valve's text KeyValues format: either a string value or a section with child keys.</summary>
public sealed class VdfNode
{
    private const int MaxDepth = 64;

    private readonly List<VdfNode> _children = [];

    private VdfNode(string key, string? value)
    {
        Key = key;
        Value = value;
    }

    public string Key { get; }

    /// <summary>The value, or <see langword="null"/> when this node is a section.</summary>
    public string? Value { get; }

    /// <summary>Child keys in file order, duplicates included. Empty for a value.</summary>
    public IReadOnlyList<VdfNode> Children => _children;

    /// <summary>The first child with the given key, ignoring case.</summary>
    public VdfNode? this[string key] =>
        _children.Find(child => string.Equals(child.Key, key, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Parses a whole document. The returned root has an empty key and holds the top-level keys,
    /// so a manifest is read as <c>Parse(text)["AppState"]</c>.
    /// </summary>
    /// <exception cref="FormatException">The text is malformed; the message contains the line number.</exception>
    public static VdfNode Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var root = new VdfNode(string.Empty, null);
        var openSections = new Stack<VdfNode>();
        openSections.Push(root);
        var reader = new Reader(text);

        while (true)
        {
            Token token = reader.Next();
            switch (token.Kind)
            {
                case TokenKind.End when openSections.Count > 1:
                    throw Error($"Section \"{openSections.Peek().Key}\" is not closed", token.Line);

                case TokenKind.End:
                    return root;

                case TokenKind.SectionEnd when openSections.Count == 1:
                    throw Error("Unexpected '}'", token.Line);

                case TokenKind.SectionEnd:
                    openSections.Pop();
                    break;

                case TokenKind.SectionStart:
                    throw Error("Section has no key", token.Line);

                default:
                    VdfNode node = ReadNode(reader, token);
                    openSections.Peek()._children.Add(node);
                    if (node.Value is null)
                    {
                        // The root does not count as a level.
                        if (openSections.Count > MaxDepth)
                        {
                            throw Error($"Sections are nested deeper than {MaxDepth} levels", token.Line);
                        }

                        openSections.Push(node);
                    }

                    break;
            }
        }
    }

    private static VdfNode ReadNode(Reader reader, Token key)
    {
        // A condition follows a value, or stands between the key and '{' of a section.
        reader.SkipConditions();
        Token next = reader.Next();
        switch (next.Kind)
        {
            case TokenKind.SectionStart:
                return new VdfNode(key.Text, null);

            case TokenKind.Text:
                reader.SkipConditions();
                return new VdfNode(key.Text, next.Text);

            default:
                throw Error($"Key \"{key.Text}\" has no value", key.Line);
        }
    }

    private static FormatException Error(string problem, int line) => new($"{problem} (line {line}).");

    private enum TokenKind
    {
        End,
        Text,
        SectionStart,
        SectionEnd,
    }

    private readonly record struct Token(TokenKind Kind, string Text, int Line);

    private sealed class Reader(string text)
    {
        private int _position = text.StartsWith('\uFEFF') ? 1 : 0;
        private int _line = 1;

        public Token Next()
        {
            SkipWhitespaceAndComments();
            if (_position == text.Length)
            {
                return new Token(TokenKind.End, string.Empty, _line);
            }

            switch (text[_position])
            {
                case '{':
                    _position++;
                    return new Token(TokenKind.SectionStart, string.Empty, _line);

                case '}':
                    _position++;
                    return new Token(TokenKind.SectionEnd, string.Empty, _line);

                case '"':
                    return ReadQuoted();

                default:
                    return ReadUnquoted();
            }
        }

        /// <summary>Skips platform conditions such as <c>[$WIN32]</c> or <c>[!$X360]</c>.</summary>
        public void SkipConditions()
        {
            SkipWhitespaceAndComments();
            while (StartsWith("[$") || StartsWith("[!$"))
            {
                int length = text.AsSpan(_position).IndexOfAny(']', '\n');
                if (length < 0 || text[_position + length] != ']')
                {
                    throw Error("Condition is not closed", _line);
                }

                _position += length + 1;
                SkipWhitespaceAndComments();
            }
        }

        private Token ReadQuoted()
        {
            int startLine = _line;
            var value = new StringBuilder();
            for (_position++; _position < text.Length; _position++)
            {
                char current = text[_position];
                if (current == '"')
                {
                    _position++;
                    return new Token(TokenKind.Text, value.ToString(), startLine);
                }

                if (current == '\\' && _position + 1 < text.Length && Unescape(text[_position + 1]) is char unescaped)
                {
                    value.Append(unescaped);
                    _position++;
                    continue;
                }

                if (current == '\n')
                {
                    _line++;
                }

                value.Append(current);
            }

            throw Error("Quoted text is not closed", startLine);
        }

        private Token ReadUnquoted()
        {
            int start = _position;
            while (_position < text.Length
                && !char.IsWhiteSpace(text[_position])
                && text[_position] is not ('"' or '{' or '}'))
            {
                _position++;
            }

            return new Token(TokenKind.Text, text[start.._position], _line);
        }

        // An unknown escape is not an error: the backslash stays in the value.
        private static char? Unescape(char escaped) => escaped switch
        {
            '\\' => '\\',
            '"' => '"',
            'n' => '\n',
            't' => '\t',
            _ => null,
        };

        private void SkipWhitespaceAndComments()
        {
            while (_position < text.Length)
            {
                if (StartsWith("//"))
                {
                    int length = text.AsSpan(_position).IndexOf('\n');
                    _position = length < 0 ? text.Length : _position + length;
                }
                else if (char.IsWhiteSpace(text[_position]))
                {
                    if (text[_position] == '\n')
                    {
                        _line++;
                    }

                    _position++;
                }
                else
                {
                    return;
                }
            }
        }

        private bool StartsWith(string prefix) =>
            text.AsSpan(_position).StartsWith(prefix, StringComparison.Ordinal);
    }
}
