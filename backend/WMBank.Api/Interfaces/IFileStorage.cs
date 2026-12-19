namespace WMBank.Api.Interfaces;

public interface IFileStorage
{
    Task WriteAsync(string key, Stream source);
    Task<Stream> ReadAsync(string key);
    Task DeleteAsync(string key);
}
