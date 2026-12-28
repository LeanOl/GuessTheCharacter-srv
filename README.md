# GuessTheCharacter-srv

.NET 10 layered monolith backend for **Guess the Character**.

## Architecture

- `src/GuessTheCharacter.Domain` — Entities, enums, domain rules, and exceptions (zero external dependencies).
- `src/GuessTheCharacter.Application` — Use-case services, DTOs, AI prompt/response guardrails, and port interfaces.
- `src/GuessTheCharacter.Infrastructure` — Azure Cosmos DB Free Tier & Local JSON repositories, Azure AI Foundry / OpenAI-compatible & stub AI clients, Azure Communication Services & console email senders, JWT/CSRF/rate limiting.
- `src/GuessTheCharacter.Api` — ASP.NET Core HTTP API, cookie management, CORS, Origin/CSRF protection, and security headers.
- `tests/GuessTheCharacter.Tests` — Unit and API integration tests.
- `data/characters.seed.json` — Curated English character profiles (<= 20k tokens each), synced on startup.
- `docs/adr/` — Architecture Decision Records.
- `infra/azure/` — Azure CLI deployment, budget-alert, and teardown scripts.

## Local Development

```powershell
dotnet restore GuessTheCharacter.sln
dotnet test GuessTheCharacter.sln
dotnet run --project src/GuessTheCharacter.Api
```

The API runs on `http://localhost:5050` with local JSON persistence, deterministic stub AI, and console OTP logging (check terminal output for the 6-digit login code).
