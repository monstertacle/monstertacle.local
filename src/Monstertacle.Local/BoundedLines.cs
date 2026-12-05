using System.Text;

namespace Monstertacle.Local;

internal sealed class BoundedLines(StreamReader reader)
{
    private const int MaxCharacters = 1024 * 1024;
    private readonly char[] buffer = new char[4096];
    private int start;
    private int end;

    internal async Task<string> ReadAsync(CancellationToken token)
    {
        var line = new StringBuilder();
        while (true)
        {
            if (start == end)
            {
                end = await reader.ReadAsync(buffer.AsMemory(), token);
                start = 0;
                if (end == 0) throw new EndOfStreamException();
            }
            int newline = Array.IndexOf(buffer, '\n', start, end - start);
            int next = newline < 0 ? end : newline;
            if (line.Length + next - start > MaxCharacters) throw new InvalidDataException();
            line.Append(buffer, start, next - start);
            start = next;
            if (newline >= 0) { start++; return line.ToString(); }
        }
    }
}
