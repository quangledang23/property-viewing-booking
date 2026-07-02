---
name: security-audit
description: Security audit for this Property Viewing Slots app (ASP.NET Core 8 + JWT + EF Core/Postgres + React/nginx/Docker). Use when asked to review security, check for vulnerabilities, harden auth, before a release, or after touching auth, config, controllers, CORS, secrets, or the Docker setup. Project-specific companion to the built-in /security-review.
---

# Security review — Property Viewing Slots

A stack-specific security pass. Work through every section, gather evidence with
the commands/greps below, then report findings ranked by severity. Prefer
concrete failure scenarios ("an anonymous caller can X because Y at file:line")
over generic advice.

## How to run it

1. Read the relevant code before judging — don't rely on memory.
2. Run the automated checks (dependencies + secrets scan) first.
3. Walk the checklist. For each item mark: ✅ OK / ⚠️ Risk / ❌ Vulnerability.
4. Report: severity (Critical/High/Medium/Low), file:line, why it's exploitable,
   and the smallest fix. Do not fix silently — surface first unless asked.

## Automated checks

```bash
# Vulnerable NuGet packages
cd backend && dotnet list package --vulnerable --include-transitive

# Vulnerable npm packages
cd frontend && npm audit --omit=dev

# Secrets that must NOT be real/committed (JWT key, DB password)
#   -> use Grep for: "Key"|"Password"|"ConnectionStrings"|"Secret"|"apikey"
```

## Checklist

### 1. Authentication & JWT
- `[Authorize]` present on every state-changing/protected endpoint; `[AllowAnonymous]`
  only where intended (`login`, `search`, `properties`).
- Booking user id comes from the JWT claim (`ClaimTypes.NameIdentifier`), never
  from the request body — confirm `CreateBookingRequest` has no `UserId`.
- `TokenValidationParameters`: ValidateIssuer/Audience/Lifetime/IssuerSigningKey
  all `true`; `ClockSkew` small; token expiry reasonable.
- HS256 signing key ≥ 32 bytes; **not** the committed dev key in production;
  loaded from env/secret store, not `appsettings.json`.
- No sensitive data (password hash, roles beyond need) leaked in claims.

### 2. Secrets & configuration
- `appsettings*.json` contains no real secrets — the dev JWT key and Postgres
  password are placeholders and overridden by env in prod (`Jwt__Key`,
  `ConnectionStrings__Postgres`). Flag any real secret committed to git.
- `docker-compose.yml` default DB creds are for local only; document that prod
  must override them.

### 3. Passwords & data protection
- Passwords are hashed (bcrypt/PBKDF2/Argon2), not plaintext. **Current code
  stores demo passwords in plaintext** — flag as High for any real deployment.
- HTTPS enforced in production (`UseHttpsRedirection`/HSTS) or terminated at a
  proxy; tokens never sent over plain HTTP in prod.

### 4. Input validation & injection
- All DB access goes through EF Core LINQ (parameterized) — no raw SQL string
  concatenation. Grep for `FromSql`, `ExecuteSql`, string-built queries.
- Search range is bounded (`MaxSearchDays`) to prevent resource exhaustion;
  `propertyId`/dates validated.

### 5. CORS
- Policy is restrictive (loopback-only here) — never `AllowAnyOrigin()` combined
  with `AllowCredentials()`. In the Docker setup nginx makes calls same-origin,
  so CORS should not be relied on for security.

### 6. Rate limiting & abuse
- `/api/auth/login` and `/api/viewings` have rate limiting / lockout to blunt
  brute force and booking spam. **Currently missing** — flag as Medium.
- Per-user booking cap (`Booking:MaxActiveBookingsPerUser`) is enforced.

### 7. Error handling & info leakage
- Login failures return a generic message (no account enumeration).
- No stack traces / detailed exceptions returned to clients in production.
- Swagger is exposed only in Development.

### 8. HTTP security headers (nginx)
- Recommend adding `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`,
  `Referrer-Policy`, and a `Content-Security-Policy` in `frontend/nginx.conf`.

### 9. Containers
- Images run as non-root where practical; no secrets baked into layers
  (`VITE_API_BASE` is fine — it's public build config).
- Base images are current; `.dockerignore` prevents copying `bin/obj/node_modules`.

### 10. Frontend
- JWT is stored in `localStorage` for refresh-persistence (accepted UX trade-off);
  it is dropped once expired. Flag the XSS exposure and note the httpOnly-cookie
  alternative rather than treating it as a surprise.
- No secrets in the bundle; user-controlled strings rendered safely by React.

## Severity guide
- **Critical/High:** auth bypass, secret exposure, plaintext passwords in a real
  deployment, injection.
- **Medium:** missing rate limiting, missing HTTPS enforcement, weak headers.
- **Low:** hardening nice-to-haves, defense-in-depth.

Cross-check findings against the README "Next Steps" so known-and-accepted
demo limitations are labelled as such, not reported as surprises.
