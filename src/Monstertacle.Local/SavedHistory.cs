using System.Text.Json;

namespace Monstertacle.Local;

internal sealed class SavedHistory(string payload, string attempt)
{
    internal bool Complete { get; set; }
    internal SavedItem? Item { get; private set; }

    internal bool Observe(JsonElement turns)
    {
        foreach (var turn in turns.EnumerateArray())
        {
            if (turn.GetProperty("itemsView").GetString() != "full") return false;
            foreach (var item in turn.GetProperty("items").EnumerateArray())
            {
                if (!ObserveItem(turn, item)) return false;
            }
        }
        return true;
    }

    private bool ObserveItem(JsonElement turn, JsonElement item)
    {
        if (item.GetProperty("type").GetString() != "functionCallOutput" || item.GetProperty("name").GetString() != "monstertacle_completion" ||
            item.TryGetProperty("namespace", out var scope) && scope.ValueKind != JsonValueKind.Null) return true;
        var output = item.GetProperty("output");
        if (output.ValueKind != JsonValueKind.String) return true;
        string text = output.GetString()!;
        if (text != payload) return !CarriesAttempt(text);
        var id = item.GetProperty("id").GetString();
        if (Item is not null || string.IsNullOrWhiteSpace(id) || id.Length > 128) return false;
        Item = new(turn.GetProperty("id").GetGuid().ToString(), id);
        return true;
    }

    private bool CarriesAttempt(string text)
    {
        try
        {
            using var doc = JsonDocument.Parse(text);
            return doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("attempt", out var value) &&
                value.ValueKind == JsonValueKind.String && value.GetString() == attempt;
        }
        catch (JsonException) { return false; }
    }
}
