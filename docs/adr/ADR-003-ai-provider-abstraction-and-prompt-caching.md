# ADR-003: Provider-Agnostic AI Abstraction and Prompt Cache Optimization

- **Status:** Accepted
- **Date:** 2026-12-28

## Context

Every player question triggers an LLM call against the secret character's wiki-like profile. We need the cheapest on-demand DeepSeek model on Azure, maximized prompt cache hits to cut repeated input-token costs, and effortless migration to any internal or external AI provider in the future.

## Decision

1. **Two-tier abstraction:** `GameService` depends on `ICharacterOracle`, which delegates raw LLM transport to a minimal provider-agnostic `IAiCompletionClient` accepting `(StaticSystemPrompt, UserMessage, MaxOutputTokens, Temperature, CachePartitionKey)`.
2. **Azure AI Foundry Serverless (`DeepSeek-V3`):** Deployed as a Serverless Pay-as-you-go API (`$0` idle cost, billed strictly per token) rather than Managed Compute GPU instances. Accessed through `OpenAiCompatibleAiCompletionClient`, which can target Azure AI Foundry, direct DeepSeek API, OpenAI, Groq, or local Ollama solely via configuration (`Ai:Endpoint`, `Ai:ApiKey`, `Ai:Model`, `Ai:ApiKeyHeaderName`).
3. **Cache-hit optimization:** `AiPromptBuilder` constructs a byte-for-byte deterministic `system` message containing fixed oracle rules followed by the immutable character `WikiSummary` (with zero timestamps, session IDs, or chat history). Only the latest player question is sent as the `user` message, allowing automatic prefix caching across questions for the same character.
4. **Offline development:** `DeterministicStubAiCompletionClient` runs locally and in CI tests at `$0` cost.

## Consequences

- **Positive:** Zero idle GPU burn, high prompt-cache hit rates on multi-question games, and trivial provider migration without touching business logic.
- **Negative:** Because only the last user message is sent, the AI does not see prior Q&A turns; this is intentional for cache efficiency and fits independent yes/no trivia questions.
