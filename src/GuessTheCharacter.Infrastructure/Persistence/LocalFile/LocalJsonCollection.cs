using System.Text.Json;
using GuessTheCharacter.Infrastructure.Options;
using Microsoft.Extensions.Options;

namespace GuessTheCharacter.Infrastructure.Persistence.LocalFile;

internal sealed class LocalJsonCollection<T>
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    private readonly string? _filePath;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private List<T>? _cache;

    public LocalJsonCollection(IOptions<DatabaseOptions> options, string fileName)
    {
        string directory = options.Value.LocalDataDirectory;
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
            _filePath = Path.Combine(directory, fileName);
        }
    }

    public async Task<IReadOnlyList<T>> ReadAllAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            List<T> items = await EnsureLoadedAsync(cancellationToken);
            return items.ToArray();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task MutateAsync(Action<List<T>> mutator, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            List<T> items = await EnsureLoadedAsync(cancellationToken);
            mutator(items);
            await PersistAsync(items, cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<List<T>> EnsureLoadedAsync(CancellationToken cancellationToken)
    {
        if (_cache is not null)
        {
            return _cache;
        }

        if (_filePath is null || !File.Exists(_filePath))
        {
            _cache = new List<T>();
            return _cache;
        }

        string raw = await File.ReadAllTextAsync(_filePath, cancellationToken);
        _cache = string.IsNullOrWhiteSpace(raw)
            ? new List<T>()
            : JsonSerializer.Deserialize<List<T>>(raw, JsonOptions) ?? new List<T>();
        return _cache;
    }

    private async Task PersistAsync(List<T> items, CancellationToken cancellationToken)
    {
        if (_filePath is null)
        {
            return;
        }

        string tempPath = $"{_filePath}.{Guid.NewGuid():N}.tmp";
        string serialized = JsonSerializer.Serialize(items, JsonOptions);
        await File.WriteAllTextAsync(tempPath, serialized, cancellationToken);
        File.Move(tempPath, _filePath, overwrite: true);
    }
}
