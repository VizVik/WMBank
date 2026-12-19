using WMBank.Api.Interfaces;

namespace WMBank.Api.Services;

public sealed class LocalFileStorage(IWebHostEnvironment environment, IConfiguration config) : IFileStorage
{
    private readonly string root = config["Storage:Root"] ?? Path.Combine(environment.ContentRootPath, "kyc-storage");

    private string Location(string key)
    {
        if (!Guid.TryParseExact(key, "N", out _)) throw new InvalidOperationException("Invalid storage key.");
        return Path.Combine(root, key);
    }

    public async Task WriteAsync(string key, Stream source)
    {
        Directory.CreateDirectory(root);
        var path = Location(key);
        var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true);
        try
        {
            await using (output)
            {
                await source.CopyToAsync(output);
            }
        }
        catch
        {
            File.Delete(path);
            throw;
        }
    }

    public Task<Stream> ReadAsync(string key) => Task.FromResult<Stream>(File.OpenRead(Location(key)));

    public Task DeleteAsync(string key)
    {
        File.Delete(Location(key));
        return Task.CompletedTask;
    }
}
