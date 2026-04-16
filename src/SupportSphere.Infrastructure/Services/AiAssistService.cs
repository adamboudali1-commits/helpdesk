using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using System.Text.Json;
using SupportSphere.Application.Abstractions.Persistence;
using SupportSphere.Application.Abstractions.Services;
using SupportSphere.Application.DTOs.Ai;
using SupportSphere.Infrastructure.Data;
using SupportSphere.Infrastructure.Options;

namespace SupportSphere.Infrastructure.Services;

public class AiAssistService : IAiAssistService
{
    private static readonly string[] GeminiFallbackModels =
    [
        "gemini-flash-latest",
        "gemini-2.0-flash-lite",
        "gemini-2.0-flash-lite-001"
    ];

    private static readonly string[] GroqFallbackModels =
    [
        "llama-3.1-8b-instant",
        "llama-3.3-70b-versatile"
    ];

    private static readonly object QuotaLock = new();
    private static readonly Queue<DateTimeOffset> RequestWindow = new();
    private static DateTimeOffset? CooldownUntilUtc;
    private const int LocalMaxRequestsPerMinute = 20;

    private sealed record ProviderCallResult(bool Success, string? Message = null, HttpStatusCode? StatusCode = null, string? ErrorMessage = null, int RetryAfterSeconds = 0);

    private readonly IUnitOfWork _unitOfWork;
    private readonly SupportSphereDbContext _context;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly GroqAiOptions _groqAiOptions;
    private readonly GoogleAiOptions _googleAiOptions;
    private readonly ILogger<AiAssistService> _logger;

    public AiAssistService(
        IUnitOfWork unitOfWork,
        SupportSphereDbContext context,
        IHttpClientFactory httpClientFactory,
        IOptions<GroqAiOptions> groqAiOptions,
        IOptions<GoogleAiOptions> googleAiOptions,
        ILogger<AiAssistService> logger)
    {
        _unitOfWork = unitOfWork;
        _context = context;
        _httpClientFactory = httpClientFactory;
        _groqAiOptions = groqAiOptions.Value;
        _googleAiOptions = googleAiOptions.Value;
        _logger = logger;
    }

    public async Task<string> ChatAsync(string prompt, IReadOnlyList<AiChatMessageDto>? history = null, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(prompt))
        {
            throw new ArgumentException("Prompt is required.", nameof(prompt));
        }

        var localWaitSeconds = AcquireQuotaSlot();
        if (localWaitSeconds > 0)
        {
            return $"High traffic detected. Please retry in {localWaitSeconds}s to stay within quota.";
        }

        var conversation = (history ?? Array.Empty<AiChatMessageDto>())
            .Where(m => !string.IsNullOrWhiteSpace(m.Content))
            .TakeLast(12)
            .Select(m => new AiChatMessageDto
            {
                Role = string.Equals(m.Role, "assistant", StringComparison.OrdinalIgnoreCase) ? "assistant" : "user",
                Content = m.Content.Trim()
            })
            .ToList();

        conversation.Add(new AiChatMessageDto
        {
            Role = "user",
            Content = prompt.Trim()
        });

        ProviderCallResult? lastFailure = null;

        if (!string.IsNullOrWhiteSpace(_groqAiOptions.ApiKey))
        {
            var groqCall = await TryChatWithGroqAsync(conversation, cancellationToken);
            if (groqCall.Success)
            {
                return AppendNovecClosingIfConversationEnded(groqCall.Message!, prompt);
            }

            lastFailure = groqCall;
            if (groqCall.StatusCode == HttpStatusCode.TooManyRequests && groqCall.RetryAfterSeconds > 0)
            {
                ApplyCooldown(groqCall.RetryAfterSeconds);
            }
        }

        if (!string.IsNullOrWhiteSpace(_googleAiOptions.ApiKey))
        {
            var geminiCall = await TryChatWithGeminiAsync(conversation, cancellationToken);
            if (geminiCall.Success)
            {
                return AppendNovecClosingIfConversationEnded(geminiCall.Message!, prompt);
            }

            lastFailure = geminiCall;
            if (geminiCall.StatusCode == HttpStatusCode.TooManyRequests && geminiCall.RetryAfterSeconds > 0)
            {
                ApplyCooldown(geminiCall.RetryAfterSeconds);
            }
        }

        if (lastFailure?.StatusCode == HttpStatusCode.TooManyRequests)
        {
            var wait = Math.Max(GetCooldownSeconds(), lastFailure.RetryAfterSeconds);
            return wait > 0
                ? $"AI provider is busy. Please retry in about {wait}s."
                : "AI provider is temporarily rate-limited. Please retry shortly.";
        }

        if (lastFailure?.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            return "AI provider authentication failed. Please verify configured API keys.";
        }

        if (lastFailure?.StatusCode == HttpStatusCode.NotFound)
        {
            return "Configured AI model is unavailable. Please update model settings.";
        }

        if (!string.IsNullOrWhiteSpace(lastFailure?.ErrorMessage))
        {
            _logger.LogWarning("AI provider fallback exhausted. Last error: {Error}", lastFailure.ErrorMessage);
        }

        if (string.IsNullOrWhiteSpace(_groqAiOptions.ApiKey) && string.IsNullOrWhiteSpace(_googleAiOptions.ApiKey))
        {
            return "No AI provider API key is configured.";
        }

        return "AI service is temporarily unavailable. Please try again in a moment.";
    }

    private async Task<ProviderCallResult> TryChatWithGroqAsync(IReadOnlyList<AiChatMessageDto> conversation, CancellationToken cancellationToken)
    {
        var configuredModel = string.IsNullOrWhiteSpace(_groqAiOptions.Model)
            ? "llama-3.1-8b-instant"
            : _groqAiOptions.Model.Trim();

        var candidateModels = new List<string> { configuredModel };
        candidateModels.AddRange(GroqFallbackModels.Where(model => !candidateModels.Contains(model, StringComparer.OrdinalIgnoreCase)));

        var client = _httpClientFactory.CreateClient();
        ProviderCallResult? lastFailure = null;

        foreach (var model in candidateModels)
        {
            var body = new
            {
                model,
                messages = new[]
                {
                    new { role = "system", content = _groqAiOptions.SystemPrompt }
                }.Concat(conversation.Select(turn => new { role = turn.Role == "assistant" ? "assistant" : "user", content = turn.Content })),
                temperature = 0.35,
                max_tokens = 900,
                stream = false
            };

            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.groq.com/openai/v1/chat/completions")
                {
                    Content = JsonContent.Create(body)
                };
                request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {_groqAiOptions.ApiKey}");

                using var response = await client.SendAsync(request, cancellationToken);
                var payload = await response.Content.ReadAsStringAsync(cancellationToken);

                if (response.IsSuccessStatusCode)
                {
                    var text = TryExtractGroqAssistantText(payload);
                    if (!string.IsNullOrWhiteSpace(text))
                    {
                        if (!string.Equals(model, configuredModel, StringComparison.OrdinalIgnoreCase))
                        {
                            _logger.LogInformation("Groq response served by fallback model {Model} after configured model {ConfiguredModel}.", model, configuredModel);
                        }

                        return new ProviderCallResult(true, text);
                    }

                    lastFailure = new ProviderCallResult(false, StatusCode: response.StatusCode, ErrorMessage: "Empty response from Groq.");
                    continue;
                }

                var retryAfter = ParseRetryAfterSeconds(response, payload);
                var error = TryExtractApiError(payload) ?? payload;
                _logger.LogWarning("Groq call failed for model {Model} with status {StatusCode}. Error: {Error}", model, response.StatusCode, error);
                lastFailure = new ProviderCallResult(false, StatusCode: response.StatusCode, ErrorMessage: error, RetryAfterSeconds: retryAfter);

                if (response.StatusCode == HttpStatusCode.NotFound)
                {
                    continue;
                }

                break;
            }
            catch (HttpRequestException exception)
            {
                _logger.LogWarning(exception, "Groq call failed for model {Model} due to network error.", model);
                lastFailure = new ProviderCallResult(false, ErrorMessage: exception.Message);
            }
        }

        return lastFailure ?? new ProviderCallResult(false, ErrorMessage: "Groq request failed.");
    }

    private async Task<ProviderCallResult> TryChatWithGeminiAsync(IReadOnlyList<AiChatMessageDto> conversation, CancellationToken cancellationToken)
    {
        var configuredModel = string.IsNullOrWhiteSpace(_googleAiOptions.Model)
            ? "gemini-flash-latest"
            : _googleAiOptions.Model.Trim();

        var requestBody = new
        {
            systemInstruction = new
            {
                parts = new[] { new { text = _googleAiOptions.SystemPrompt } }
            },
            contents = conversation.Select(turn => new
            {
                role = turn.Role == "assistant" ? "model" : "user",
                parts = new[] { new { text = turn.Content } }
            }),
            generationConfig = new
            {
                temperature = 0.35,
                maxOutputTokens = 900
            }
        };

        var client = _httpClientFactory.CreateClient();
        var candidateModels = new List<string> { configuredModel };
        candidateModels.AddRange(GeminiFallbackModels.Where(model => !candidateModels.Contains(model, StringComparer.OrdinalIgnoreCase)));
        ProviderCallResult? lastFailure = null;

        foreach (var model in candidateModels)
        {
            var endpoint = $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(model)}:generateContent?key={Uri.EscapeDataString(_googleAiOptions.ApiKey)}";

            try
            {
                using var response = await client.PostAsJsonAsync(endpoint, requestBody, cancellationToken);
                var payload = await response.Content.ReadAsStringAsync(cancellationToken);

                if (response.IsSuccessStatusCode)
                {
                    var text = TryExtractGeminiAssistantText(payload);
                    if (!string.IsNullOrWhiteSpace(text))
                    {
                        if (!string.Equals(model, configuredModel, StringComparison.OrdinalIgnoreCase))
                        {
                            _logger.LogInformation("Gemini response served by fallback model {Model} after configured model {ConfiguredModel}.", model, configuredModel);
                        }

                        return new ProviderCallResult(true, text);
                    }

                    lastFailure = new ProviderCallResult(false, StatusCode: response.StatusCode, ErrorMessage: "Empty response from Gemini.");
                    continue;
                }

                var retryAfter = ParseRetryAfterSeconds(response, payload);
                var error = TryExtractApiError(payload) ?? payload;
                _logger.LogWarning("Gemini call failed for model {Model} with status {StatusCode}. Error: {Error}", model, response.StatusCode, error);
                lastFailure = new ProviderCallResult(false, StatusCode: response.StatusCode, ErrorMessage: error, RetryAfterSeconds: retryAfter);

                if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.TooManyRequests)
                {
                    continue;
                }

                break;
            }
            catch (HttpRequestException exception)
            {
                _logger.LogWarning(exception, "Gemini call failed for model {Model} due to network error.", model);
                lastFailure = new ProviderCallResult(false, ErrorMessage: exception.Message);
            }
        }

        return lastFailure ?? new ProviderCallResult(false, ErrorMessage: "Gemini request failed.");
    }

    private static string? TryExtractGeminiAssistantText(string payload)
    {
        using var jsonDocument = JsonDocument.Parse(payload);
        if (!jsonDocument.RootElement.TryGetProperty("candidates", out var candidates)
            || candidates.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        foreach (var candidate in candidates.EnumerateArray())
        {
            if (!candidate.TryGetProperty("content", out var content)
                || !content.TryGetProperty("parts", out var parts)
                || parts.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            var fragments = parts.EnumerateArray()
                .Where(part => part.TryGetProperty("text", out _))
                .Select(part => part.GetProperty("text").GetString())
                .Where(text => !string.IsNullOrWhiteSpace(text))
                .ToList();

            if (fragments.Count > 0)
            {
                return string.Join(Environment.NewLine, fragments);
            }
        }

        return null;
    }

    private static string? TryExtractGroqAssistantText(string payload)
    {
        using var jsonDocument = JsonDocument.Parse(payload);
        if (!jsonDocument.RootElement.TryGetProperty("choices", out var choices)
            || choices.ValueKind != JsonValueKind.Array
            || choices.GetArrayLength() == 0)
        {
            return null;
        }

        foreach (var choice in choices.EnumerateArray())
        {
            if (!choice.TryGetProperty("message", out var message)
                || !message.TryGetProperty("content", out var content)
                || content.ValueKind != JsonValueKind.String)
            {
                continue;
            }

            var text = content.GetString();
            if (!string.IsNullOrWhiteSpace(text))
            {
                return text;
            }
        }

        return null;
    }

    private static string? TryExtractApiError(string payload)
    {
        using var jsonDocument = JsonDocument.Parse(payload);
        if (!jsonDocument.RootElement.TryGetProperty("error", out var error))
        {
            return null;
        }

        if (error.TryGetProperty("message", out var messageElement)
            && messageElement.ValueKind == JsonValueKind.String)
        {
            return messageElement.GetString();
        }

        return null;
    }

    private static int AcquireQuotaSlot()
    {
        lock (QuotaLock)
        {
            var now = DateTimeOffset.UtcNow;

            if (CooldownUntilUtc.HasValue && CooldownUntilUtc.Value > now)
            {
                return (int)Math.Ceiling((CooldownUntilUtc.Value - now).TotalSeconds);
            }

            while (RequestWindow.Count > 0 && (now - RequestWindow.Peek()).TotalSeconds >= 60)
            {
                RequestWindow.Dequeue();
            }

            if (RequestWindow.Count >= LocalMaxRequestsPerMinute)
            {
                var oldest = RequestWindow.Peek();
                var wait = Math.Max(1, (int)Math.Ceiling(60 - (now - oldest).TotalSeconds));
                return wait;
            }

            RequestWindow.Enqueue(now);
            return 0;
        }
    }

    private static void ApplyCooldown(int seconds)
    {
        if (seconds <= 0)
        {
            return;
        }

        lock (QuotaLock)
        {
            var next = DateTimeOffset.UtcNow.AddSeconds(seconds + 1);
            if (!CooldownUntilUtc.HasValue || CooldownUntilUtc.Value < next)
            {
                CooldownUntilUtc = next;
            }
        }
    }

    private static int GetCooldownSeconds()
    {
        lock (QuotaLock)
        {
            if (!CooldownUntilUtc.HasValue)
            {
                return 0;
            }

            var remaining = CooldownUntilUtc.Value - DateTimeOffset.UtcNow;
            return remaining.TotalSeconds > 0 ? (int)Math.Ceiling(remaining.TotalSeconds) : 0;
        }
    }

    private static int ParseRetryAfterSeconds(HttpResponseMessage response, string payload)
    {
        if (response.Headers.TryGetValues("retry-after", out var retryAfterValues))
        {
            var retryHeaderValue = retryAfterValues.FirstOrDefault();
            if (int.TryParse(retryHeaderValue, out var headerSeconds) && headerSeconds > 0)
            {
                return headerSeconds;
            }
        }

        var match = Regex.Match(payload, "\\\"retryDelay\\\"\\s*:\\s*\\\"(?<seconds>\\d+)s\\\"", RegexOptions.IgnoreCase);
        if (!match.Success)
        {
            return 0;
        }

        return int.TryParse(match.Groups["seconds"].Value, out var seconds) ? seconds : 0;
    }

    private static string AppendNovecClosingIfConversationEnded(string response, string prompt)
    {
        var content = string.IsNullOrWhiteSpace(response) ? "You're welcome." : response.Trim();
        if (!IsConversationEndingPrompt(prompt))
        {
            return content;
        }

        if (content.Contains("Novec vous souhaite une excellente journée.", StringComparison.OrdinalIgnoreCase)
            || content.Contains("Novec vous souhaite une excellente journee.", StringComparison.OrdinalIgnoreCase))
        {
            return content;
        }

        return string.Concat(content.TrimEnd(), Environment.NewLine, Environment.NewLine, "Novec vous souhaite une excellente journée.");
    }

    private static bool IsConversationEndingPrompt(string prompt)
    {
        if (string.IsNullOrWhiteSpace(prompt))
        {
            return false;
        }

        return Regex.IsMatch(
            prompt,
            "\\b(?:goodbye|bye|see\\s+you|thanks|thank\\s+you|thx|au\\s+revoir|merci)\\b",
            RegexOptions.IgnoreCase);
    }

    public async Task<AiSuggestionDto> GenerateSuggestionAsync(string title, string description, CancellationToken cancellationToken = default)
    {
        var content = $"{title} {description}".ToLowerInvariant();
        var suggestedCategory = "Technical";
        var tags = new List<string>();

        if (content.Contains("invoice") || content.Contains("billing") || content.Contains("payment") || content.Contains("refund"))
        {
            suggestedCategory = "Billing";
            tags.Add("refund");
            tags.Add("billing");
        }
        else if (content.Contains("login") || content.Contains("password") || content.Contains("account") || content.Contains("auth"))
        {
            suggestedCategory = "Account";
            tags.Add("login");
            tags.Add("authentication");
        }
        else
        {
            tags.Add("technical");
            tags.Add("investigation");
        }

        if (content.Contains("urgent") || content.Contains("down") || content.Contains("critical"))
        {
            tags.Add("urgent");
            tags.Add("sla");
        }

        var similarTickets = await _unitOfWork.Tickets.GetSimilarAsync(title, description, 3, cancellationToken);
        var canned = await _context.CannedResponses
            .AsNoTracking()
            .Where(x => x.IsShared)
            .OrderBy(x => x.Title)
            .Take(3)
            .Select(x => x.Body)
            .ToListAsync(cancellationToken);

        return new AiSuggestionDto
        {
            SuggestedCategory = suggestedCategory,
            SuggestedTags = tags.Distinct().ToList(),
            Summary = description.Length > 280 ? description[..280] + "..." : description,
            SimilarTicketIds = similarTickets.Select(x => x.Id).ToList(),
            CannedResponses = canned
        };
    }

    public async Task<string> BuildTicketSummaryAsync(Guid ticketId, CancellationToken cancellationToken = default)
    {
        var ticket = await _unitOfWork.Tickets.GetTicketWithDetailsAsync(ticketId, cancellationToken);
        if (ticket == null)
        {
            return "Ticket not found.";
        }

        var lastComment = ticket.Comments.OrderByDescending(x => x.CreatedDateUtc).FirstOrDefault();
        return $"Ticket {ticket.TicketNumber}: {ticket.Title}. Status: {ticket.Status}. Priority: {ticket.Priority}. " +
               $"Comments: {ticket.Comments.Count}. Last update: {(lastComment?.CreatedDateUtc.ToString("u") ?? "No comments yet")}.";
    }

    public async Task<IReadOnlyList<string>> GetSuggestedCannedResponsesAsync(Guid ticketId, CancellationToken cancellationToken = default)
    {
        var ticket = await _unitOfWork.Tickets.GetTicketWithDetailsAsync(ticketId, cancellationToken);
        if (ticket == null)
        {
            return Array.Empty<string>();
        }

        var key = ticket.Title.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(key))
        {
            return await _context.CannedResponses
                .Where(x => x.IsShared)
                .Take(5)
                .Select(x => x.Body)
                .ToListAsync(cancellationToken);
        }

        return await _context.CannedResponses
            .Where(x => x.IsShared && (x.Title.ToLower().Contains(key) || x.Body.ToLower().Contains(key)))
            .Take(5)
            .Select(x => x.Body)
            .ToListAsync(cancellationToken);
    }
}
