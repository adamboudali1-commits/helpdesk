namespace SupportSphere.Application.Common;

public class OperationResult
{
    public bool Succeeded { get; set; }
    public string Message { get; set; } = string.Empty;

    public static OperationResult Success(string message = "Success") => new()
    {
        Succeeded = true,
        Message = message
    };

    public static OperationResult Failure(string message) => new()
    {
        Succeeded = false,
        Message = message
    };
}
