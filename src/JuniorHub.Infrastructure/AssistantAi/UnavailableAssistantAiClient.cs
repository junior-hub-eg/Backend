using JuniorHub.Application.Assistant;
using JuniorHub.Application.Discovery;
using Microsoft.Extensions.Logging;

namespace JuniorHub.Infrastructure.AssistantAi;

/// <summary>
/// Used in Production while AssistantAi:BaseUrl or AssistantAi:SigningKeyPem is not set: every question gets the
/// prepared fallback reply, and the rest of the API keeps working.
/// </summary>
internal sealed class UnavailableAssistantAiClient(ILogger<UnavailableAssistantAiClient> logger) : IAssistantAiClient
{
    public Task<AiCallResult<AssistantAiReply>> ReplyAsync(AssistantAiRequest request, CancellationToken cancellationToken)
    {
        logger.LogWarning("Assistant AI is not configured: set AssistantAi__BaseUrl and AssistantAi__SigningKeyPem");
        return Task.FromResult(AiCallResult<AssistantAiReply>.Failed("not configured"));
    }
}
