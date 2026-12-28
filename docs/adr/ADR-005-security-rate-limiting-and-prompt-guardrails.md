# ADR-005: Security Controls, Rate Limiting, and AI Prompt Guardrails

- **Status:** Accepted
- **Date:** 2026-12-28

## Context

Public game endpoints calling paid AI and email services are exposed to abuse, automated spam, cross-site request forgery, and prompt-injection attempts trying to extract the secret character name or profile.

## Decision

Enforce defense in depth across API, Application, and AI layers:

1. **Authorized Web Client & CSRF:**
   - Strict CORS allowlist (`Auth:AllowedOrigins`) with credentials.
   - `ClientOriginAndCsrfMiddleware` validates `Origin`/`Referer` on all state-changing `/api/*` requests and requires a Double-Submit CSRF match (`gtc_csrf` cookie == `X-CSRF-Token` header) on authenticated/session mutations.
   - `SecurityHeadersMiddleware` emits `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: no-referrer`, and `Cache-Control: no-store` for API responses.
2. **Rate Limiting:**
   - Sliding-window server-side limit of `10 messages/minute` per account (and globally shared across all clients using `guest-shared-account`).
   - OTP requests rate-limited per normalized email (`5 / 15 min`) and per client IP (`10 / 15 min`), plus 5-attempt lockout per OTP challenge.
3. **Input & Prompt-Injection Guardrails:**
   - `QuestionSanitizer` strips control characters, enforces `<= 30 words` and `<= 200 characters`, and blocks known prompt-hijack patterns.
   - `AiPromptBuilder` isolates player text as untrusted input with strict single-line output instructions.
   - `AiResponseGuard` strips markdown/newlines, caps output at `140 characters`, and scans with word-boundary regexes against the secret character's canonical name and all aliases, substituting a safe fallback if any leak is detected.
4. **Secret Isolation:** `GameSessionDto` never includes `SecretCharacterId` and only populates `RevealedCharacterName` once `Status` is `Won` or `GivenUp`.

## Consequences

- **Positive:** Protects student Azure credits from runaway AI/email bills and prevents trivial cheating or unauthorized third-party API consumption.
- **Negative:** Strict `Origin` validation means non-browser CLI callers cannot call mutating endpoints without explicitly matching an allowed origin and CSRF token.
