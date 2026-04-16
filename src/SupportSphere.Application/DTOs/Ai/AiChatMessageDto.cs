namespace SupportSphere.Application.DTOs.Ai;

public class AiChatMessageDto
{
    public string Role { get; set; } = "user";
    public string Content { get; set; } = string.Empty;
}
