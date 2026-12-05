using System.Text.Json;

namespace Monstertacle.Local;

internal sealed record ObservedTurn(string Attempt, string Turn)
{
    private const string Name = "observed-turn.json";

    internal static async Task SaveAsync(string directory, string attempt, string turn, CancellationToken token)
    {
        string temporary = Path.Combine(directory, "observed-turn.tmp");
        await using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            await JsonSerializer.SerializeAsync(stream, new ObservedTurn(attempt, turn), LocalProtocol.Json, token);
            stream.Flush(true);
        }
        File.Move(temporary, Path.Combine(directory, Name), true);
    }

    internal static bool Agrees(string directory, string attempt, string turn)
    {
        string path = Path.Combine(directory, Name);
        if (!File.Exists(path)) return true;
        using var stream = File.OpenRead(path);
        var observed = JsonSerializer.Deserialize<ObservedTurn>(stream, LocalProtocol.Json) ?? throw new InvalidDataException();
        return observed.Attempt != attempt || observed.Turn == turn;
    }
}
