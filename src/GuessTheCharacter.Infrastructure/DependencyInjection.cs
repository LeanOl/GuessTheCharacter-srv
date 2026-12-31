using GuessTheCharacter.Application.Abstractions.Ai;
using GuessTheCharacter.Application.Abstractions.Persistence;
using GuessTheCharacter.Application.Abstractions.Security;
using GuessTheCharacter.Application.Abstractions.System;
using GuessTheCharacter.Application.Services;
using GuessTheCharacter.Infrastructure.Ai;
using GuessTheCharacter.Infrastructure.Options;
using GuessTheCharacter.Infrastructure.Persistence.Cosmos;
using GuessTheCharacter.Infrastructure.Persistence.LocalFile;
using GuessTheCharacter.Infrastructure.Persistence.Seeding;
using GuessTheCharacter.Infrastructure.Security;
using GuessTheCharacter.Infrastructure.SystemServices;
using Microsoft.Azure.Cosmos;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace GuessTheCharacter.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddGuessTheCharacterCore(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<DatabaseOptions>(configuration.GetSection(DatabaseOptions.SectionName));
        services.Configure<AiOptions>(configuration.GetSection(AiOptions.SectionName));
        services.Configure<EmailOptions>(configuration.GetSection(EmailOptions.SectionName));
        services.Configure<AuthOptions>(configuration.GetSection(AuthOptions.SectionName));

        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<IRandomCharacterSelector, CryptoRandomCharacterSelector>();
        services.AddSingleton<ITokenService, JwtTokenService>();
        services.AddSingleton<IRateLimiter, SlidingWindowRateLimiter>();

        services.AddSingleton<QuestionSanitizer>();
        services.AddSingleton<AiPromptBuilder>();
        services.AddSingleton<AiResponseGuard>();
        services.AddScoped<ICharacterOracle, CharacterOracleService>();
        services.AddScoped<AuthService>();
        services.AddScoped<GameService>();

        RegisterPersistence(services, configuration);
        RegisterAiProvider(services, configuration);
        RegisterEmailSender(services, configuration);

        services.AddSingleton<CharacterRosterSeeder>();
        services.AddHostedService(sp => sp.GetRequiredService<CharacterRosterSeeder>());
        return services;
    }

    private static void RegisterPersistence(IServiceCollection services, IConfiguration configuration)
    {
        DatabaseOptions dbOptions = configuration.GetSection(DatabaseOptions.SectionName).Get<DatabaseOptions>() ?? new();
        if (string.Equals(dbOptions.Provider, "Cosmos", StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(dbOptions.CosmosConnectionString))
            {
                throw new InvalidOperationException(
                    "Database:CosmosConnectionString must be configured when Database:Provider is Cosmos.");
            }

            services.AddSingleton(_ => new CosmosClient(
                dbOptions.CosmosConnectionString,
                new CosmosClientOptions
                {
                    ConnectionMode = ConnectionMode.Gateway,
                    MaxRetryAttemptsOnRateLimitedRequests = 30,
                    MaxRetryWaitTimeOnRateLimitedRequests = TimeSpan.FromSeconds(120),
                    SerializerOptions = new CosmosSerializationOptions
                    {
                        PropertyNamingPolicy = CosmosPropertyNamingPolicy.CamelCase
                    }
                }));

            services.AddSingleton<CosmosDatabaseContext>();
            services.AddSingleton<ICharacterRepository, CosmosCharacterRepository>();
            services.AddSingleton<IUserRepository, CosmosUserRepository>();
            services.AddSingleton<IGameSessionRepository, CosmosGameSessionRepository>();
            services.AddSingleton<IOtpChallengeRepository, CosmosOtpChallengeRepository>();
            services.AddSingleton<IRefreshTokenRepository, CosmosRefreshTokenRepository>();
            return;
        }

        services.AddSingleton<ICharacterRepository, LocalCharacterRepository>();
        services.AddSingleton<IUserRepository, LocalUserRepository>();
        services.AddSingleton<IGameSessionRepository, LocalGameSessionRepository>();
        services.AddSingleton<IOtpChallengeRepository, LocalOtpChallengeRepository>();
        services.AddSingleton<IRefreshTokenRepository, LocalRefreshTokenRepository>();
    }

    private static void RegisterAiProvider(IServiceCollection services, IConfiguration configuration)
    {
        AiOptions aiOptions = configuration.GetSection(AiOptions.SectionName).Get<AiOptions>() ?? new();
        if (string.Equals(aiOptions.Provider, "OpenAiCompatible", StringComparison.OrdinalIgnoreCase))
        {
            services.AddHttpClient<IAiCompletionClient, OpenAiCompatibleAiCompletionClient>(client =>
            {
                client.Timeout = TimeSpan.FromSeconds(Math.Clamp(aiOptions.TimeoutSeconds, 5, 60));
            });
            return;
        }

        services.AddSingleton<IAiCompletionClient, DeterministicStubAiCompletionClient>();
    }

    private static void RegisterEmailSender(IServiceCollection services, IConfiguration configuration)
    {
        EmailOptions emailOptions = configuration.GetSection(EmailOptions.SectionName).Get<EmailOptions>() ?? new();
        if (string.Equals(emailOptions.Provider, "AzureCommunicationServices", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<IEmailSender, AzureCommunicationEmailSender>();
            return;
        }

        services.AddSingleton<IEmailSender, ConsoleEmailSender>();
    }
}
