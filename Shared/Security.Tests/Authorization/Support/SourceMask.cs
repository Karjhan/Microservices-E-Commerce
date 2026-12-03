using System.Text;

namespace Shared.Security.Tests.Authorization.Support;

internal static class SourceMask
{
    public static string Apply(string source)
    {
        var result = new StringBuilder(source.Length);
        var index = 0;

        while (index < source.Length)
        {
            var current = source[index];
            var next = index + 1 < source.Length ? source[index + 1] : '\0';

            if (current == '/' && next == '/')
            {
                while (index < source.Length && source[index] != '\n')
                {
                    result.Append(' ');
                    index++;
                }

                continue;
            }

            if (current == '/' && next == '*')
            {
                while (index < source.Length && !(source[index] == '*' && index + 1 < source.Length && source[index + 1] == '/'))
                {
                    result.Append(source[index] == '\n' ? '\n' : ' ');
                    index++;
                }

                result.Append("  ");
                index += 2;
                continue;
            }

            if (current == '"' || (current == '@' && next == '"') || (current == '$' && next == '"'))
            {
                var verbatim = current == '@' || (current == '$' && index + 2 < source.Length && source[index + 2] == '@');
                while (source[index] != '"')
                {
                    result.Append(source[index]);
                    index++;
                }

                result.Append('"');
                index++;

                while (index < source.Length)
                {
                    var c = source[index];
                    if (!verbatim && c == '\\')
                    {
                        result.Append("  ");
                        index += 2;
                        continue;
                    }

                    if (c == '"')
                    {
                        if (verbatim && index + 1 < source.Length && source[index + 1] == '"')
                        {
                            result.Append("  ");
                            index += 2;
                            continue;
                        }

                        break;
                    }

                    result.Append(c == '\n' ? '\n' : ' ');
                    index++;
                }

                result.Append('"');
                index++;
                continue;
            }

            if (current == '\'')
            {
                result.Append('\'');
                index++;
                while (index < source.Length && source[index] != '\'')
                {
                    if (source[index] == '\\')
                    {
                        result.Append(' ');
                        index++;
                    }

                    result.Append(' ');
                    index++;
                }

                result.Append('\'');
                index++;
                continue;
            }

            result.Append(current);
            index++;
        }

        return result.ToString();
    }

    public static int FindClosing(string masked, int openIndex, char open, char close)
    {
        var depth = 0;
        for (var i = openIndex; i < masked.Length; i++)
        {
            if (masked[i] == open)
            {
                depth++;
            }
            else if (masked[i] == close && --depth == 0)
            {
                return i;
            }
        }

        throw new InvalidOperationException($"No closing '{close}' found for the '{open}' at position {openIndex}.");
    }
}
