# ADR-008: 10,000+ Character Taxonomy, Lightweight Index, and On-Demand Profile Loading

## Status
Accepted

## Context
Expanding the character roster from 500 entries to 10,000+ non-duplicated entries across five broader, player-friendly categories (`Anime Media`, `Western Media`, `Video Games`, `Comics & Superheroes`, and `Misc`) introduces three engineering constraints on Azure for Students Free Tier (`0.5 GiB` Container App memory, `min-replicas=0` scale-to-zero, and Cosmos DB Free Tier):

1. **Startup Latency & Seeding Timeout:** Upserting 10,000+ character documents during HTTP container startup would exceed Container Apps startup probe timeouts and slow every cold start.
2. **Cold-Start RU & Memory Cost:** Reading all 10,000+ full `wikiSummary` documents (`SELECT * FROM c`) into API RAM on every cold start would consume thousands of RUs and tens of megabytes of heap unnecessarily, when a match only ever needs the `wikiSummary` of its single secret character.
3. **Same-Name Disambiguation:** Across 10,000+ characters, legitimately distinct characters share the same name across different franchises (for example, `Joker (Batman)` vs `Joker (Persona 5)`).

## Decision
1. **Five Broad Categories:** Consolidate the media taxonomy into `Anime Media` (anime, manga, gachas, and anime-styled JRPGs), `Western Media` (non-superhero movies, TV, and adapted book franchises), `Video Games` (non-anime games), `Comics & Superheroes` (Marvel, DC, and comic-origin movies/TV/games), and `Misc` (book-only literature, mythology, folklore, brand mascots, and pop culture). Remove the standalone `Books` category.
2. **Lightweight In-Memory Index + 1 RU On-Demand Point-Reads:** Introduce `CharacterIndexEntry` (`Id`, `Name`, `Aliases`, `Franchise`, `Medium`) separate from `CharacterProfile`. `CosmosCharacterRepository.GetIndexAsync` executes a projected Cosmos query (`SELECT c.id, c.name, c.aliases, c.franchise, c.medium FROM c`) cached in memory, while `GetByIdAsync` performs a single 1 RU Cosmos point-read (`ReadItemAsync`) backed by a bounded in-memory cache (`MaxCachedFullProfiles = 256`).
3. **Dedicated One-Shot Seeding (`--seed-only`):** Add `Database:SeedOnStartup` (default `true` locally/in tests, set to `false` in production Container Apps) and a `--seed-only` CLI flag on `GuessTheCharacter.Api` that runs `CharacterRosterSeeder.SyncAllAsync`, upserting new/changed profiles and purging obsolete character IDs before exiting.
4. **Compressed Roster Delivery & Disambiguated Guesses:** Enable Brotli/Gzip response compression on JSON endpoints and add `Franchise` to `CharacterSummaryDto`. Accept optional `CharacterId` and `"Name (Franchise)"` labels on `POST /api/game/sessions/{id}/guesses` so distinct characters sharing a name never collide.

## Consequences
- **Positive:** Cold starts stay fast and low-memory on `0.5 GiB` containers, Cosmos DB RU usage remains well within the Free Tier allowance, `/api/game/characters` compresses to a compact payload (~250–350 KB), and disambiguated guesses work deterministically across 10,000+ entries.
- **Trade-offs:** Deploying roster dataset changes requires running `--seed-only` once per roster update rather than relying on automatic web startup seeding.
