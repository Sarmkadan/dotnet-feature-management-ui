using FeatureManagement.Ui;

namespace FeatureManagement.Ui.Tests;

public class JsonFileFeatureFlagStoreTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "fmui-tests", Guid.NewGuid().ToString("N"));

    private string FilePath => Path.Combine(_directory, "flags.json");

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_directory))
            {
                Directory.Delete(_directory, recursive: true);
            }
        }
        catch (IOException)
        {
            // Best-effort cleanup of the temp directory; a leftover file must not fail the test run.
        }
        catch (UnauthorizedAccessException)
        {
            // Best-effort cleanup of the temp directory; a leftover file must not fail the test run.
        }
    }

    [Fact]
    public async Task GetAllAsync_MissingFile_ReturnsEmpty()
    {
        var store = new JsonFileFeatureFlagStore(FilePath);

        IReadOnlyList<FeatureFlagDescriptor> result = await store.GetAllAsync();

        Assert.Empty(result);
        Assert.False(File.Exists(FilePath));
    }

    [Fact]
    public async Task SetAsync_CreatesFileAndDirectory()
    {
        string nestedPath = Path.Combine(_directory, "nested", "flags.json");
        Assert.False(Directory.Exists(Path.GetDirectoryName(nestedPath)));
        var store = new JsonFileFeatureFlagStore(nestedPath);

        await store.SetAsync("Alpha", true);

        Assert.True(File.Exists(nestedPath));
    }

    [Fact]
    public async Task SetAsync_ThenGetAsync_RoundTripsState()
    {
        var writer = new JsonFileFeatureFlagStore(FilePath);
        await writer.SetAsync("Alpha", true, "alice");

        var reader = new JsonFileFeatureFlagStore(FilePath);
        FeatureFlagDescriptor? result = await reader.GetAsync("Alpha");

        Assert.NotNull(result);
        Assert.True(result.Enabled);
        Assert.Equal("alice", result.ModifiedBy);
        Assert.NotNull(result.LastModifiedUtc);
    }

    [Fact]
    public async Task SetAsync_ExistingFlag_PreservesDescription()
    {
        Directory.CreateDirectory(_directory);
        await File.WriteAllTextAsync(
            FilePath,
            """[{"name":"Beta","enabled":false,"description":"Beta program"}]""");
        var store = new JsonFileFeatureFlagStore(FilePath);

        await store.SetAsync("Beta", true);

        FeatureFlagDescriptor? result = await store.GetAsync("Beta");
        Assert.NotNull(result);
        Assert.True(result.Enabled);
        Assert.Equal("Beta program", result.Description);
    }

    [Fact]
    public async Task GetAsync_IsCaseInsensitive()
    {
        var store = new JsonFileFeatureFlagStore(FilePath);
        await store.SetAsync("Beta", true);

        FeatureFlagDescriptor? result = await store.GetAsync("beta");

        Assert.NotNull(result);
        Assert.Equal("Beta", result.Name);
    }

    [Fact]
    public async Task GetAllAsync_IsSortedByName()
    {
        var store = new JsonFileFeatureFlagStore(FilePath);
        await store.SetAsync("Gamma", true);
        await store.SetAsync("alpha", false);
        await store.SetAsync("Beta", true);

        IReadOnlyList<FeatureFlagDescriptor> result = await store.GetAllAsync();

        Assert.Equal(["alpha", "Beta", "Gamma"], result.Select(flag => flag.Name));
    }

    [Fact]
    public async Task FileContent_IsCamelCaseJsonArray()
    {
        var store = new JsonFileFeatureFlagStore(FilePath);

        await store.SetAsync("Alpha", true);

        string content = await File.ReadAllTextAsync(FilePath);
        string trimmed = content.TrimStart();
        Assert.StartsWith("[", trimmed);
        Assert.Contains("\"name\"", content);
        Assert.Contains("\"enabled\"", content);
    }

    [Fact]
    public void Constructor_EmptyPath_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => new JsonFileFeatureFlagStore(string.Empty));
    }

    [Fact]
    public async Task LeavesNoTempFileBehind()
    {
        var store = new JsonFileFeatureFlagStore(FilePath);

        await store.SetAsync("Alpha", true);

        Assert.Empty(Directory.GetFiles(_directory, "*.tmp", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task SetAsync_CancelledDuringSave_LeavesNoTempFile()
    {
        var store = new JsonFileFeatureFlagStore(FilePath);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => store.SetAsync("Alpha", true, cancellationToken: cts.Token));

        Assert.Empty(TempFiles());
    }

    [Fact]
    public async Task SetAsync_TwoStoreInstancesSameFile_ParallelWrites_FileStaysValidJson()
    {
        var stores = new[] { new JsonFileFeatureFlagStore(FilePath), new JsonFileFeatureFlagStore(FilePath) };

        Task[] writes = Enumerable.Range(0, 50)
            .Select(index => Task.Run(() => SetWithRetryAsync(stores[index % 2], $"Flag{index}", index % 2 == 0)))
            .ToArray();
        await Task.WhenAll(writes);

        string content = await File.ReadAllTextAsync(FilePath);
        var options = new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        List<FeatureFlagDescriptor>? flags = System.Text.Json.JsonSerializer.Deserialize<List<FeatureFlagDescriptor>>(content, options);
        Assert.NotNull(flags);
        Assert.Empty(TempFiles());
    }

    private IReadOnlyList<string> TempFiles() =>
        Directory.Exists(_directory)
            ? Directory.GetFiles(_directory, "*.tmp", SearchOption.AllDirectories)
            : [];

    private static async Task SetWithRetryAsync(JsonFileFeatureFlagStore store, string name, bool enabled)
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                await store.SetAsync(name, enabled, "tester");
                return;
            }
            catch (IOException) when (attempt < 10)
            {
                await Task.Delay(10);
            }
        }
    }

    [Fact]
    public async Task GetAllAsync_MalformedJson_ThrowsStoreExceptionWithPath()
    {
        Directory.CreateDirectory(_directory);
        await File.WriteAllTextAsync(FilePath, "[{");
        var store = new JsonFileFeatureFlagStore(FilePath);

        FeatureFlagStoreException exception =
            await Assert.ThrowsAsync<FeatureFlagStoreException>(() => store.GetAllAsync());

        Assert.Equal(Path.GetFullPath(FilePath), exception.FilePath);
        Assert.Contains(Path.GetFullPath(FilePath), exception.Message);
        Assert.IsType<System.Text.Json.JsonException>(exception.InnerException);
    }

    [Fact]
    public async Task GetAllAsync_NullElement_Throws()
    {
        Directory.CreateDirectory(_directory);
        await File.WriteAllTextAsync(FilePath, "[null]");
        var store = new JsonFileFeatureFlagStore(FilePath);

        FeatureFlagStoreException exception =
            await Assert.ThrowsAsync<FeatureFlagStoreException>(() => store.GetAllAsync());

        Assert.Contains("null entry", exception.Message);
    }

    [Fact]
    public async Task GetAllAsync_DuplicateNamesDifferentCase_Throws()
    {
        Directory.CreateDirectory(_directory);
        await File.WriteAllTextAsync(
            FilePath,
            """[{"name":"A","enabled":true},{"name":"a","enabled":false}]""");
        var store = new JsonFileFeatureFlagStore(FilePath);

        FeatureFlagStoreException exception =
            await Assert.ThrowsAsync<FeatureFlagStoreException>(() => store.GetAllAsync());

        Assert.Contains("'a'", exception.Message);
    }

    [Fact]
    public async Task GetAllAsync_EmptyFile_ReturnsEmpty()
    {
        Directory.CreateDirectory(_directory);
        await File.WriteAllBytesAsync(FilePath, []);
        var store = new JsonFileFeatureFlagStore(FilePath);

        IReadOnlyList<FeatureFlagDescriptor> result = await store.GetAllAsync();

        Assert.Empty(result);
    }

    [Fact]
    public async Task GetAllAsync_LiteralNull_ReturnsEmpty()
    {
        Directory.CreateDirectory(_directory);
        await File.WriteAllTextAsync(FilePath, "null");
        var store = new JsonFileFeatureFlagStore(FilePath);

        IReadOnlyList<FeatureFlagDescriptor> result = await store.GetAllAsync();

        Assert.Empty(result);
    }
}
