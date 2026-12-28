using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using GuessTheCharacter.Application.Abstractions.Ai;
using GuessTheCharacter.Domain.Exceptions;
using GuessTheCharacter.Infrastructure.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GuessTheCharacter.Infrastructure.Ai;

public sealed class OpenAiCompatibleAiCompletionClient : IAiCompletionClient
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly HttpClient _httpClient;
    private readonly AiOptions _options;
    private readonly ILogger<OpenAiCompatibleAiCompletionClient> _logger;

    public OpenAiCompatibleAiCompletionClient(
        HttpClient httpClient,
        IOptions<AiOptions> options,
        ILogger<OpenAiCompatibleAiCompletionClient> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<AiCompletionResult> CompleteAsync(
        AiCompletionRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_options.Endpoint) || string.IsNullOrWhiteSpace(_options.ApiKey))
        {
            throw new DomainException(
                DomainErrorCode.ExternalServiceUnavailable,
                "AI provider endpoint or API key is not configured.");
        }

        ChatCompletionPayload payload = new(
            Model: _options.Model,
            Temperature: _options.SendTemperature ? request.Temperature : null,
            MaxTokens: _options.UseMaxCompletionTokens ? null : request.MaxOutputTokens,
            MaxCompletionTokens: _options.UseMaxCompletionTokens ? request.MaxOutputTokens : null,
            Messages: new[]
            {
                new ChatMessagePayload("system", request.StaticSystemPrompt),
                new ChatMessagePayload("user", request.UserMessage)
            });

        string endpointUrl = BuildChatCompletionsUrl(_options.Endpoint);
        using HttpRequestMessage httpRequest = new(HttpMethod.Post, endpointUrl);
        AttachAuthenticationHeader(httpRequest);
        httpRequest.Content = new StringContent(
            JsonSerializer.Serialize(payload, SerializerOptions),
            Encoding.UTF8,
            "application/json");

        using HttpResponseMessage response = await _httpClient.SendAsync(httpRequest, cancellationToken);
        string rawBody = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogWarning(
                "AI completion request failed with status {StatusCode} for model {Model}",
                (int)response.StatusCode,
                _options.Model);
            throw new DomainException(
                DomainErrorCode.ExternalServiceUnavailable,
                "The AI oracle is temporarily unavailable. Please try again.");
        }

        ChatCompletionResponse? parsed = JsonSerializer.Deserialize<ChatCompletionResponse>(rawBody, SerializerOptions);
        string content = parsed?.Choices?.FirstOrDefault()?.Message?.Content ?? string.Empty;
        int promptTokens = parsed?.Usage?.PromptTokens ?? 0;
        int cachedTokens = parsed?.Usage?.PromptTokensDetails?.CachedTokens ?? 0;
        int completionTokens = parsed?.Usage?.CompletionTokens ?? 0;

        _logger.LogInformation(
            "AI oracle completed for {CachePartitionKey}: prompt={PromptTokens}, cached={CachedTokens}, completion={CompletionTokens}",
            request.CachePartitionKey,
            promptTokens,
            cachedTokens,
            completionTokens);

        return new AiCompletionResult(content, promptTokens, cachedTokens, completionTokens);
    }

    private void AttachAuthenticationHeader(HttpRequestMessage request)
    {
        if (string.Equals(_options.ApiKeyHeaderName, "Authorization", StringComparison.OrdinalIgnoreCase))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ApiKey);
            return;
        }

        request.Headers.TryAddWithoutValidation(_options.ApiKeyHeaderName, _options.ApiKey);
    }

    private static string BuildChatCompletionsUrl(string configuredEndpoint)
    {
        string trimmed = configuredEndpoint.TrimEnd('/');
        if (trimmed.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase))
        {
            return trimmed;
        }

        return $"{trimmed}/chat/completions";
    }

    private sealed record ChatCompletionPayload(
        string Model,
        double? Temperature,
        int? MaxTokens,
        int? MaxCompletionTokens,
        ChatMessagePayload[] Messages);

    private sealed record ChatMessagePayload(string Role, string Content);

    private sealed record ChatCompletionResponse(
        List<ChatChoicePayload>? Choices,
        UsagePayload? Usage);

    private sealed record ChatChoicePayload(ChatMessagePayload? Message);

    private sealed record UsagePayload(
        int PromptTokens,
        int CompletionTokens,
        PromptTokensDetailsPayload? PromptTokensDetails);

    private sealed record PromptTokensDetailsPayload(int CachedTokens);
}
