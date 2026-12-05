
using Newtonsoft.Json;
using TqkLibrary.Avalonia.ToolKit.Interfaces.Services;
using TqkLibrary.Utils;

public class DesktopDataStorageService : IDataStorageService
{
    readonly string _dir;
    readonly JsonSerializerSettings? _serializerSettings;
    public bool IsFullTypeName { get; set; } = false;
    public DesktopDataStorageService(string dir, JsonSerializerSettings? serializerSettings = null)
    {
        this._dir = dir;
        Directory.CreateDirectory(_dir);
        _serializerSettings = serializerSettings;
    }

    public virtual Task<TData?> GetAsync<TData>()
        => GetAsync<TData>(typeof(TData).GetNameFixed(IsFullTypeName) + ".json");

    public virtual async Task<TData?> GetAsync<TData>(string key)
    {
        if (key is null) throw new ArgumentNullException(nameof(key));
        if (!key.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            key += ".json";
        if (Path.GetFileName(key) != key)
            throw new ArgumentException($"Key must be a plain file name without directory parts: '{key}'", nameof(key));
        string? json = await ReadFileKeyAsync(key);
        if (string.IsNullOrWhiteSpace(json)) return default!;
        return JsonConvert.DeserializeObject<TData>(json!, _serializerSettings);
    }
    public virtual Task SetAsync<TData>(TData value) => SetAsync<TData>(typeof(TData).GetNameFixed(IsFullTypeName) + ".json", value);



    // Per-instance cache: different instances may point to different directories.
    // File lookup is case-insensitive, so the cache key is too.
    readonly Dictionary<string, string> _cache = new(StringComparer.OrdinalIgnoreCase);
    readonly SemaphoreSlim _writeLock = new(1, 1);
    public virtual async Task SetAsync<TData>(string key, TData value)
    {
        if (key is null) throw new ArgumentNullException(nameof(key));
        if (!key.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            key += ".json";
        if (Path.GetFileName(key) != key)
            throw new ArgumentException($"Key must be a plain file name without directory parts: '{key}'", nameof(key));
        string value_str = JsonConvert.SerializeObject(value, _serializerSettings);
        string filePath = Path.Combine(_dir, key);
        await _writeLock.WaitAsync().ConfigureAwait(false);
        try
        {
            // Write to a temp file then swap, so a crash mid-write never leaves a truncated file.
            string tempPath = filePath + ".tmp";
            try
            {
                using (StreamWriter fileStream = new StreamWriter(tempPath, false))
                {
                    await fileStream.WriteAsync(value_str).ConfigureAwait(false);
                }
                if (File.Exists(filePath))
                    File.Replace(tempPath, filePath, null);
                else
                    File.Move(tempPath, filePath);
            }
            catch
            {
                try { File.Delete(tempPath); } catch { }
                throw;
            }
            // Cache only after the file is persisted, so a failed write never leaves a phantom value.
            lock (_cache) _cache[key] = value_str;
        }
        finally
        {
            _writeLock.Release();
        }
    }

    async Task<string?> ReadFileKeyAsync(string name)
    {
        lock (_cache)
        {
            if (_cache.TryGetValue(name, out string? cached)) return cached;
        }
        var file = Directory.GetFiles(_dir).Select(x => new FileInfo(x)).FirstOrDefault(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (file?.Exists == true)
        {
            // FileShare.Delete/ReadWrite so an open reader never blocks File.Replace in SetAsync.
            string value;
            using (var stream = new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var reader = new StreamReader(stream))
            {
                value = await reader.ReadToEndAsync().ConfigureAwait(false);
            }
            lock (_cache)
            {
                // A concurrent SetAsync may have stored a newer value meanwhile.
                if (_cache.TryGetValue(name, out string? newer)) return newer;
                _cache[name] = value;
            }
            return value;
        }
        return null;
    }
}