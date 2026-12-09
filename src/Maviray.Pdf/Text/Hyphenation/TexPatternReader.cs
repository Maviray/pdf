using System.Globalization;

namespace Maviray.Pdf.Text.Hyphenation;

/// <summary>
/// Reads a hyph-utf8 pattern file (spec HY-02; P3.11 plan, rulings 1 and 2):
/// <list type="bullet">
/// <item>its <c>\patterns{…}</c> and <c>\hyphenation{…}</c> blocks, each at most once, the first required;</item>
/// <item>its typesetting minimums, from the header's <c>hyphenmins:</c> entry, else 2 and 3, TeX's defaults. As in TeX,
/// a minimum below 1 counts as 1.</item>
/// </list>
/// A comment runs from <c>%</c> to the line's end, <c>\message{…}</c> is skipped, and <c>\endinput</c> ends the file.
/// </summary>
internal static class TexPatternReader
{
    private const string PatternsCommand = "\\patterns";
    private const string ExceptionsCommand = "\\hyphenation";
    private const char ByteOrderMark = (char)0xFEFF;

    /// <exception cref="FormatException">The file is malformed. The message begins <c>Line n:</c>.</exception>
    public static TexPatternFile Read(string content)
    {
        ArgumentNullException.ThrowIfNull(content);

        // A string read from a file saved with a byte order mark starts with one, as the stream overload's reader drops.
        if (content.Length > 0 && content[0] == ByteOrderMark)
        {
            content = content[1..];
        }

        var lines = content.Split('\n');
        var tokens = Tokens(lines);
        List<string>? patterns = null;
        List<string>? exceptions = null;
        for (var t = 0; t < tokens.Count;)
        {
            var (text, line) = tokens[t];
            if (text == "\\endinput")
            {
                break;
            }

            if (text == "\\message")
            {
                t = SkipGroup(tokens, t + 1, line, text);
                continue;
            }

            if (text is PatternsCommand or ExceptionsCommand)
            {
                var isPatterns = text == PatternsCommand;
                if ((isPatterns ? patterns : exceptions) is not null)
                {
                    throw Error(line, $"the {text} block comes twice.");
                }

                var (block, next) = ReadBlock(tokens, t + 1, line, text);
                foreach (var (token, tokenLine) in block)
                {
                    if (isPatterns)
                    {
                        CheckPattern(token, tokenLine);
                    }
                    else
                    {
                        CheckException(token, tokenLine);
                    }
                }

                var words = block.Select(entry => entry.Text).ToList();
                if (isPatterns)
                {
                    patterns = words;
                }
                else
                {
                    exceptions = words;
                }

                t = next;
                continue;
            }

            throw text.StartsWith('\\')
                ? Error(line, $"{text} isn't a command a pattern file holds.")
                : Error(line, $"'{text}' stands outside the file's blocks.");
        }

        if (patterns is null)
        {
            throw Error(LastLine(lines), "the file has no \\patterns block.");
        }

        var (left, right) = Minimums(lines);
        return new TexPatternFile(patterns, exceptions ?? [], left, right);
    }

    // Each token with its line, from 1: a brace, a command (a backslash and its letters, or the one character after it),
    // or a word, which runs to a space, a brace or a backslash. Comments are gone.
    private static List<(string Text, int Line)> Tokens(string[] lines)
    {
        var tokens = new List<(string, int)>();
        for (var l = 0; l < lines.Length; l++)
        {
            var line = lines[l].TrimEnd('\r');
            var comment = line.IndexOf('%', StringComparison.Ordinal);
            if (comment >= 0)
            {
                line = line[..comment];
            }

            for (var i = 0; i < line.Length;)
            {
                var c = line[i];
                if (char.IsWhiteSpace(c))
                {
                    i++;
                }
                else if (c is '{' or '}')
                {
                    tokens.Add((c.ToString(), l + 1));
                    i++;
                }
                else
                {
                    var end = i + 1;
                    if (c == '\\')
                    {
                        while (end < line.Length && char.IsAsciiLetter(line[end]))
                        {
                            end++;
                        }

                        end = end == i + 1 ? Math.Min(i + 2, line.Length) : end;
                    }
                    else
                    {
                        while (end < line.Length && !char.IsWhiteSpace(line[end]) && line[end] is not ('{' or '}' or '\\'))
                        {
                            end++;
                        }
                    }

                    tokens.Add((line[i..end], l + 1));
                    i = end;
                }
            }
        }

        return tokens;
    }

    // The words of a block that starts at token t with its opening brace, and the token after its closing brace.
    private static (List<(string Text, int Line)> Words, int Next) ReadBlock(List<(string Text, int Line)> tokens, int t, int line, string command)
    {
        if (t >= tokens.Count || tokens[t].Text != "{")
        {
            throw Error(line, $"{command} isn't followed by '{{'.");
        }

        var words = new List<(string, int)>();
        for (var k = t + 1; k < tokens.Count; k++)
        {
            var (text, tokenLine) = tokens[k];
            if (text == "}")
            {
                return words.Count > 0 ? (words, k + 1) : throw Error(tokenLine, $"the {command} block is empty.");
            }

            if (text is "{" || text.StartsWith('\\'))
            {
                throw Error(tokenLine, $"'{text}' can't stand in the {command} block.");
            }

            words.Add((text, tokenLine));
        }

        throw Error(line, $"the {command} block isn't closed.");
    }

    // The token after the group that starts at token t, braces nested.
    private static int SkipGroup(List<(string Text, int Line)> tokens, int t, int line, string command)
    {
        if (t >= tokens.Count || tokens[t].Text != "{")
        {
            throw Error(line, $"{command} isn't followed by '{{'.");
        }

        for (int k = t + 1, depth = 1; k < tokens.Count; k++)
        {
            depth += tokens[k].Text switch { "{" => 1, "}" => -1, _ => 0 };
            if (depth == 0)
            {
                return k + 1;
            }
        }

        throw Error(line, $"the {command} group isn't closed.");
    }

    // A pattern: characters and single digits, a dot only at either end, and at least one character that isn't a digit.
    private static void CheckPattern(string pattern, int line)
    {
        var letters = 0;
        for (var i = 0; i < pattern.Length; i++)
        {
            if (char.IsAsciiDigit(pattern[i]))
            {
                if (i + 1 < pattern.Length && char.IsAsciiDigit(pattern[i + 1]))
                {
                    throw Error(line, $"the pattern '{pattern}' has two digits in a row.");
                }

                continue;
            }

            if (pattern[i] == '.' && letters > 0 && pattern.AsSpan(i + 1).ContainsAnyExceptInRange('0', '9'))
            {
                throw Error(line, $"the pattern '{pattern}' has a dot inside it: a dot marks a word's edge.");
            }

            letters++;
        }

        if (letters == 0)
        {
            throw Error(line, $"the pattern '{pattern}' has no letter.");
        }
    }

    // An exception: characters and hyphens, which mark its points, and no digit.
    private static void CheckException(string exception, int line)
    {
        if (exception.AsSpan().ContainsAnyInRange('0', '9'))
        {
            throw Error(line, $"the exception '{exception}' has a digit: an exception marks its points with hyphens.");
        }
    }

    // The header's typesetting minimums: under "% hyphenmins:", the "typesetting:" entry's "left:" and "right:" lines.
    private static (int Left, int Right) Minimums(string[] lines)
    {
        var (left, right) = (2, 3);
        int? baseIndent = null;
        var entryIndent = int.MaxValue;
        var inTypesetting = false;
        foreach (var raw in lines)
        {
            var line = raw.TrimEnd('\r');
            if (!line.StartsWith('%'))
            {
                if (baseIndent is not null)
                {
                    break;
                }

                continue;
            }

            var body = line[1..];
            var indent = body.Length - body.TrimStart(' ').Length;
            var text = body.Trim();
            if (baseIndent is null)
            {
                baseIndent = text == "hyphenmins:" ? indent : null;
                continue;
            }

            if (indent <= baseIndent)
            {
                break;
            }

            if (text.EndsWith(':'))
            {
                (inTypesetting, entryIndent) = (text == "typesetting:", indent);
            }
            else if (inTypesetting && indent > entryIndent)
            {
                left = Value(text, "left:") ?? left;
                right = Value(text, "right:") ?? right;
            }
        }

        // TeX reads a minimum below 1 as 1, so no point stands before a word's first letter or after its last (P3.11 review).
        return (Math.Max(1, left), Math.Max(1, right));
    }

    private static int? Value(string text, string key) =>
        text.StartsWith(key, StringComparison.Ordinal)
        && int.TryParse(text.AsSpan(key.Length).Trim(), NumberStyles.None, NumberFormatInfo.InvariantInfo, out var value)
            ? value
            : null;

    private static int LastLine(string[] lines)
    {
        var last = lines.Length;
        while (last > 1 && lines[last - 1].TrimEnd('\r').Length == 0)
        {
            last--;
        }

        return last;
    }

    private static FormatException Error(int line, string reason) => new($"Line {line.ToString(NumberFormatInfo.InvariantInfo)}: {reason}");
}
