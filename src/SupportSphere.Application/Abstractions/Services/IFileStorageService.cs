namespace SupportSphere.Application.Abstractions.Services;

public interface IFileStorageService
{
    Task<string> SaveFileAsync(string fileName, string contentType, Stream data, CancellationToken cancellationToken = default);
    Task DeleteFileAsync(string storedFileName, CancellationToken cancellationToken = default);
}
