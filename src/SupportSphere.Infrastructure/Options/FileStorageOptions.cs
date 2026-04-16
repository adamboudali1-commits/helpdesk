namespace SupportSphere.Infrastructure.Options;

public class FileStorageOptions
{
    public const string SectionName = "FileStorage";
    public string BasePath { get; set; } = "wwwroot/uploads";
}
