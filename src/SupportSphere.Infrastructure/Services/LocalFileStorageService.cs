using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using SupportSphere.Application.Abstractions.Services;
using SupportSphere.Infrastructure.Options;

namespace SupportSphere.Infrastructure.Services;

public class LocalFileStorageService : IFileStorageService
{
    private readonly string _basePath;

    public LocalFileStorageService(IHostEnvironment hostEnvironment, IOptions<FileStorageOptions> options)
    {
        var configuredPath = options.Value.BasePath;
        _basePath = Path.IsPathRooted(configuredPath)
            ? configuredPath
            : Path.Combine(hostEnvironment.ContentRootPath, configuredPath);

        Directory.CreateDirectory(_basePath);
    }

    public async Task<string> SaveFileAsync(string fileName, string contentType, Stream data, CancellationToken cancellationToken = default)
    {
        var extension = Path.GetExtension(fileName);
        var storedFileName = $"{Guid.NewGuid():N}{extension}";
        var path = Path.Combine(_basePath, storedFileName);

        await using var output = File.Create(path);
        await data.CopyToAsync(output, cancellationToken);
        return storedFileName;
    }

    public Task DeleteFileAsync(string storedFileName, CancellationToken cancellationToken = default)
    {
        var path = Path.Combine(_basePath, storedFileName);
        if (File.Exists(path))
        {
            File.Delete(path);
        }

        return Task.CompletedTask;
    }
}
