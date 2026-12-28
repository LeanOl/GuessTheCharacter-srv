# ADR-002: Azure Cosmos DB Free Tier with Local JSON Fallback

- **Status:** Accepted
- **Date:** 2026-12-28

## Context

The game requires fast lookups of character wiki profiles (up to 20k tokens max each), user profiles (`id`, `username`, `unfinishedSessionIds`), minimal server-side game sessions, and expiring auth artifacts (OTPs and refresh tokens) while minimizing credit burn on Azure for Students.

## Decision

Use **Azure Cosmos DB for NoSQL (Free Tier)** in production (`1,000 RU/s` and `25 GB` permanently free per subscription) with **database-level shared manual throughput set to `400 RU/s`** across four containers:

- `characters` (`/id`) — Character profiles and aliases.
- `users` (`/id`) — User records and unfinished session IDs.
- `sessions` (`/userId`, `DefaultTimeToLive = -1`) — Minimal session state (`secretCharacterId` never exposed in API responses). Guest sessions set a 2-hour TTL for automatic cleanup.
- `authTokens` (`/partitionKey`, `DefaultTimeToLive = -1`) — Short-lived OTP challenges and refresh token rotation records with automatic document TTL expiration.

For local development and automated tests, provide a `LocalFile` persistence implementation (JSON-backed or pure in-memory when `LocalDataDirectory` is empty) behind the exact same `Application` repository interfaces.

## Consequences

- **Positive:** Permanently `$0` within free-tier bounds; database-level shared 400 RU/s avoids exceeding the 1,000 RU/s cap across 4 containers; native Cosmos TTL eliminates background cleanup jobs; zero-dependency local dev without running the heavy Cosmos Emulator.
- **Negative:** Cross-partition queries (e.g., email/username lookup on login) consume slightly more RUs than point reads, which is negligible at expected volume and bounded by the 400 RU/s cap.
