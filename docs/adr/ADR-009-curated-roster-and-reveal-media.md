# ADR-009: Curated Iconic Roster Pruning and Media-Qualified Post-Game Reveal

## Status
Accepted

## Context
After expanding the character catalog to 12,253 entries in ADR-008, real gameplay testing surfaced two usability problems:

1. **Obscure Character Dilution:** Bulk wiki pulls introduced thousands of minor side characters, seasonal/costume variants, background extras, and obscure single-entry titles, causing matches to frequently pick characters most players could not realistically deduce.
2. **Ambiguous Post-Game Reveals:** When a match ended (victory or give-up), the API only returned `RevealedCharacterName` without the character's source media, leaving players unable to tell which franchise an unfamiliar or shared-name character (such as `Joker`, `Scar`, `Rem`, or `Sora`) belonged to.

## Decision
1. **Curated ~4,700-Character Iconic Roster:** Prune the dataset from 12,253 down to 4,717 verified, non-duplicated characters focused on main protagonists, main antagonists, core main casts, and widely recognizable fan-favorites across all five categories (`Anime Media`: 1,894, `Western Media`: 1,069, `Video Games`: 860, `Comics & Superheroes`: 537, `Misc`: 357). Normalize casing and season-suffix variants in source media titles (for example, `ONE PIECE` -> `One Piece`, `Hunter x Hunter (2011)` -> `Hunter x Hunter`).
2. **Structured Post-Game Media Reveal:** Add `RevealedCharacterFranchise` to `GameSessionDto`, `SubmitGuessResultDto`, and `GiveUpResultDto` (populated strictly when `Status != Active`). The web client formats post-game reveals uniformly as `"Name (Media Title)"` in the victory chat message, give-up chat message, and bottom reveal bar, matching the Tab-autocomplete label format.

## Consequences
- **Positive:** Matches draw exclusively from recognizable main casts and icons, payload size and Cosmos DB storage shrink by ~61%, and post-game reveals clearly identify both character and source media without exposing any secret metadata while a session is active.
- **Trade-offs:** Deploying the pruned roster requires running `--seed-only` against Cosmos DB so the 7,536 removed character IDs are purged from the database.
