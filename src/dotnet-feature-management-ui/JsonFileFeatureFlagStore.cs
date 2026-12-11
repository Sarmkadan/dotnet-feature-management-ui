using System.Text.Json;

namespace FeatureManagement.Ui;

/// <summary>
/// <see cref="IFeatureFlagStore"/> that persists flags to a JSON file as an array of <see cref="FeatureFlagDescriptor"/>.
/// All reads and writes are serialized within the process, and writes are replaced atomically via a temporary file.
/// </summary>
public sealed class JsonFileFeatureFlagStore : IFeatureFlagStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
    };

    private readonly string _filePath;
    private readonly SemaphoreSlim _semaphore = new(1, 1);

    /// <summary>
    /// Creates a <see cref="JsonFileFeatureFlagStore"/> backed by the file at <paramref name="filePath"/>.
    /// The file is created on the first write; a missing file is treated as containing no flags.
    /// </summary>
    /// <param name="filePath">The path of the JSON file. Relative paths are resolved against the current directory.</param>
    /// <exception cref="ArgumentException"><paramref name="filePath"/> is null, empty or whitespace.</exception>
    public JsonFileFeatureFlagStore(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            throw new ArgumentException("A file path must be provided.", nameof(filePath));
        }

        _filePath = Path.GetFullPath(filePath);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<FeatureFlagDescriptor>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        await _semaphore.WaitAsync(cancellationToken);
        try
        {
            List<FeatureFlagDescriptor> flags = await LoadAsync(cancellationToken);

            return flags
                .OrderBy(descriptor => descriptor.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        finally
        {
            _semaphore.Release();
        }
    }

    /// <inheritdoc />
    /// <exception cref="ArgumentException"><paramref name="name"/> is null, empty or whitespace.</exception>
    public async Task<FeatureFlagDescriptor?> GetAsync(string name, CancellationToken cancellationToken = default)
    {
        ValidateName(name);

        await _semaphore.WaitAsync(cancellationToken);
        try
        {
            List<FeatureFlagDescriptor> flags = await LoadAsync(cancellationToken);

            return flags.FirstOrDefault(descriptor =>
                string.Equals(descriptor.Name, name, StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            _semaphore.Release();
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// Updates an existing flag (preserving its stored name and description), or appends a new flag with no description.
    /// </remarks>
    /// <exception cref="ArgumentException"><paramref name="name"/> is null, empty or whitespace.</exception>
    public async Task SetAsync(string name, bool enabled, string? modifiedBy = null, CancellationToken cancellationToken = default)
    {
        ValidateName(name);

        await _semaphore.WaitAsync(cancellationToken);
        try
        {
            List<FeatureFlagDescriptor> flags = await LoadAsync(cancellationToken);
            DateTimeOffset timestamp = DateTimeOffset.UtcNow;

            int index = flags.FindIndex(descriptor =>
                string.Equals(descriptor.Name, name, StringComparison.OrdinalIgnoreCase));

            if (index >= 0)
            {
                flags[index] = flags[index] with { Enabled = enabled, LastModifiedUtc = timestamp, ModifiedBy = modifiedBy };
            }
            else
            {
                flags.Add(new FeatureFlagDescriptor(name, enabled, null, timestamp, modifiedBy));
            }

            await SaveAsync(flags, cancellationToken);
        }
        finally
        {
            _semaphore.Release();
        }
    }

    private static void ValidateName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("A feature name must be provided.", nameof(name));
        }
    }

    private async Task<List<FeatureFlagDescriptor>> LoadAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(_filePath))
        {
            return new List<FeatureFlagDescriptor>();
        }

        await using FileStream stream = File.OpenRead(_filePath);
        if (stream.Length == 0)
        {
            return new List<FeatureFlagDescriptor>();
        }

        List<FeatureFlagDescriptor>? flags;
        try
        {
            flags = await JsonSerializer.DeserializeAsync<List<FeatureFlagDescriptor>>(stream, SerializerOptions, cancellationToken);
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException)
        {
            throw new FeatureFlagStoreException(
                _filePath,
                $"Failed to read feature flags from '{_filePath}': {ex.Message}",
                ex);
        }

        if (flags is null)
        {
            return new List<FeatureFlagDescriptor>();
        }

        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (FeatureFlagDescriptor? descriptor in flags)
        {
            if (descriptor is null)
            {
                throw new FeatureFlagStoreException(
                    _filePath,
                    $"Feature flag file '{_filePath}' contains a null entry.");
            }

            if (!names.Add(descriptor.Name))
            {
                throw new FeatureFlagStoreException(
                    _filePath,
                    $"Feature flag file '{_filePath}' contains a duplicate feature name '{descriptor.Name}' (names are compared ignoring case).");
            }
        }

        return flags;
    }

    private async Task SaveAsync(List<FeatureFlagDescriptor> flags, CancellationToken cancellationToken)
    {
        string? directory = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        string tempPath = Path.Combine(
            directory ?? string.Empty,
            $".{Path.GetFileName(_filePath)}.{Guid.NewGuid():N}.tmp");

        try
        {
            await using (var stream = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.Asynchronous))
            {
                await JsonSerializer.SerializeAsync(stream, flags, SerializerOptions, cancellationToken);
                await stream.FlushAsync(cancellationToken);
                stream.Flush(flushToDisk: true);
            }

            File.Move(tempPath, _filePath, overwrite: true);
        }
        catch
        {
            try
            {
                File.Delete(tempPath);
            }
            catch (IOException)
            {
                // Best-effort cleanup; the original exception is more useful to the caller.
            }
            catch (UnauthorizedAccessException)
            {
                // Best-effort cleanup; the original exception is more useful to the caller.
            }

            throw;
        }
    }
}
