# ADR-007: Multi-Language UI and Cache-Safe Per-Message AI Localization

- **Status:** Accepted
- **Date:** 2026-12-28

## Context

Players across different regions should experience the web UI and AI oracle answers in their preferred language (auto-detected from browser locale, defaulting to English if unsupported) using one neutral variation per language, without breaking prompt-cache hit rates on the English character wiki profiles.

## Decision

1. **Allowlisted neutral languages (`SupportedLanguages`):** Support 9 widely used global languages in one neutral standard variation each: `en`, `es`, `pt`, `fr`, `de`, `it`, `ja`, `ko`, `zh`. Any other language code sent to `/api/game/sessions/{id}/questions` is rejected with `400 InvalidInput`.
2. **Cache-safe AI language instruction:** Keep the `system` prompt (`StaticSystemPrompt` containing fixed rules + the character's English `WikiSummary`) byte-for-byte identical regardless of player language. Inject `Reply language: <LanguageName>` exclusively inside the `user` message alongside the player's question so:
   - Azure AI Foundry / OpenAI / DeepSeek prefix caching continues hitting across turns and even mid-match language changes.
   - Each request's `language` affects only that single response without mutating session state.
3. **Frontend auto-locale detection:** On first load, resolve `navigator.languages` / `navigator.language` base subtags against the allowlist, falling back to `en`. Switching languages via the header selector updates all UI text immediately and sends the new code on subsequent question requests.
4. **In-memory Cosmos character cache:** Cache the 500-character roster inside `CosmosCharacterRepository` after initial load (invalidated on upsert) so reads during gameplay consume 0 RUs on Cosmos DB Free Tier.

## Consequences

- **Positive:** Preserves full prompt caching across all 9 languages, adds zero database overhead per language, and slashes Cosmos DB RU usage on a 500-character roster.
- **Negative:** Character canonical names remain in their internationally recognized English/standard forms for consistent Tab autocompletion and server-side matching.
