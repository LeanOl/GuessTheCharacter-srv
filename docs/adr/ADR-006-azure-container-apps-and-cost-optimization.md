# ADR-006: Azure Container Apps Hosting and Student-Plan Cost Controls

- **Status:** Accepted
- **Date:** 2026-12-28

## Context

All infrastructure must be deployed as Docker containers on Azure via the Azure CLI under the Azure for Students plan (`$100` credit), maximizing permanent free tiers and guarding against unexpected charges.

## Decision

1. **Compute:** Deploy both `GuessTheCharacter-srv` (.NET 10 runtime container) and `GuessTheCharacter-web` (Nginx static container) on **Azure Container Apps (Consumption plan)**:
   - Permanent monthly free grant: `180,000 vCPU-seconds`, `360,000 GiB-seconds`, and `2,000,000 requests`.
   - `min-replicas=0` (scales to zero when idle -> `$0` idle cost), `max-replicas=1` (hard ceiling), `0.25 vCPU`, `0.5 GiB` RAM.
   - `--logs-destination none` on the Container Apps Environment to eliminate Azure Log Analytics workspace ingestion charges.
2. **Container Registry:** Default to **GitHub Container Registry (`ghcr.io`)**, which is free for public images, avoiding Azure Container Registry Basic's `~$5/month` fixed fee (while keeping `--registry-*` flags configurable if ACR is preferred later).
3. **Budget Alerts:** Provision an Azure Consumption Budget (`Microsoft.Consumption/budgets`) via CLI with email notifications at `50%`, `80%`, `100%` actual spend and `100%` forecasted spend against a default `$10/month` ceiling, plus a one-command teardown script (`destroy.ps1` / `destroy.sh`).

## Consequences

- **Positive:** Near-`$0` monthly idle footprint preserving Azure for Students credits almost exclusively for actual DeepSeek-V3 token usage and OTP emails.
- **Negative:** Scaling to zero introduces a brief cold start (~1-3 seconds) on the first request after an idle period.
