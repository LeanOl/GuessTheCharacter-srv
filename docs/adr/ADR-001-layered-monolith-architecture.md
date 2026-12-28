# ADR-001: Layered Monolith Backend Architecture

- **Status:** Accepted
- **Date:** 2026-12-28

## Context

The backend must stay maintainable, testable, and inexpensive to operate on Azure for Students while supporting clear dependency boundaries and swappable infrastructure (database, AI provider, email delivery).

## Decision

Organize `GuessTheCharacter-srv` as a four-project .NET 10 layered monolith with strict inward dependencies:

1. `GuessTheCharacter.Domain` — Pure business entities (`CharacterProfile`, `UserAccount`, `GameSession`, `OtpChallenge`, `RefreshTokenRecord`), enums, domain rules (`GameRules`), and typed `DomainException` errors. Zero external package dependencies.
2. `GuessTheCharacter.Application` — Use-case services (`GameService`, `AuthService`, `CharacterOracleService`), prompt/output security guardrails (`QuestionSanitizer`, `AiPromptBuilder`, `AiResponseGuard`), DTOs, and port interfaces (`ICharacterRepository`, `IAiCompletionClient`, `IEmailSender`, `IRateLimiter`, etc.). Depends only on `Domain`.
3. `GuessTheCharacter.Infrastructure` — Concrete adapters for Azure Cosmos DB, local JSON file persistence, Azure AI Foundry / OpenAI-compatible HTTP client, deterministic local AI stub, Azure Communication Services Email, console email logger, JWT/crypto token generation, and sliding-window rate limiting. Depends on `Application` and `Domain`.
4. `GuessTheCharacter.Api` — Thin ASP.NET Core HTTP presentation layer (controllers, cookie management, CORS, Origin/CSRF middleware, security headers, global domain exception mapping).

## Consequences

- **Positive:** Single deployable container keeps cold starts fast and Azure Container Apps costs inside the free tier; swapping AI, email, or database providers requires zero changes to `Domain` or `Application`.
- **Negative:** In-memory sliding-window rate limiting assumes `max-replicas=1` (matching our student-plan cap); horizontal scaling later would require swapping `IRateLimiter` for a distributed Redis/Cosmos-backed implementation.
