# ADR-004: Passwordless Email OTP, Rotating Refresh Cookies, and Shared Guest Access

- **Status:** Accepted
- **Date:** 2026-12-28

## Context

Users sign up and log in via email + one-time code, may opt into remaining signed in for 30 days, and need automatic token refresh from the authorized web client. Unauthenticated visitors must also be able to try the game via a shared guest account with global rate limits.

## Decision

1. **Unified Email + OTP:** `POST /api/auth/request-otp` sends a 6-digit numeric code (stored only as a SHA-256 hash salted with the normalized email, 10-minute TTL, max 5 failed attempts). First-time emails automatically create a `UserAccount` and prompt once in the UI to confirm or customize a username.
2. **Email abstraction:** `IEmailSender` uses Azure Communication Services Email (Azure-managed domain, pay-as-you-go pennies per thousand emails) in production and `ConsoleEmailSender` locally.
3. **Token lifecycle:**
   - Short-lived JWT access token (`15 min`) stored in an `HttpOnly` cookie (`gtc_access`).
   - Rotating opaque refresh token (`gtc_refresh`, `HttpOnly`, scoped to `/api/auth`) persisted as a SHA-256 hash with token-family tracking. Reusing a revoked refresh token immediately revokes the entire token family.
   - Checking "Remain signed in" sets a 30-day persistent refresh cookie/TTL; unchecking creates a browser-session cookie with a 12-hour server TTL.
4. **Shared guest account:** `POST /api/auth/guest` issues standard tokens for the single shared `guest-shared-account` record, automatically sharing the server-side `10 messages/minute` rate-limit bucket across all guest clients and expiring guest game sessions via 2-hour TTL.

## Consequences

- **Positive:** `HttpOnly` cookies prevent XSS token exfiltration; refresh rotation limits stolen-token impact; zero password storage liability.
- **Negative:** Cross-origin deployments (separate frontend and backend Container Apps FQDNs) require `SameSite=None; Secure` cookies and explicit CSRF mitigation (covered in ADR-005).
