using System.Text.Json;

namespace SeaBattle;

public sealed record RecordEntry(string Name, int Shots, double Seconds, DateTime Date);

/// <summary>Таблица рекордов: меньше выстрелов — выше место, затем меньше времени. Хранится в JSON.</summary>
public sealed class ScoreTable
{
    private readonly string _path = Path.Combine(AppContext.BaseDirectory, "records.json");

    public List<RecordEntry> Entries { get; private set; } = new();

    public void Load()
    {
        try
        {
            if (File.Exists(_path))
                Entries = JsonSerializer.Deserialize<List<RecordEntry>>(File.ReadAllText(_path)) ?? new();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            Entries = new();
        }
    }

    public void Add(RecordEntry entry)
    {
        Entries.Add(entry);
        Entries = Entries.OrderBy(e => e.Shots).ThenBy(e => e.Seconds).Take(10).ToList();
        Save();
    }

    private void Save()
    {
        try { File.WriteAllText(_path, JsonSerializer.Serialize(Entries)); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}
