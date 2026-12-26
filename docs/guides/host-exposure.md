# Play'Up Host — network exposure (local tool)

This guide explains **who can reach the Play'Up HTTP API** when you run `MyClub.PlayUp.Host`, what the repository assumes by default, and what is **out of scope** in the current product phase.

**Product decision (SoT):** [Play'Up Host — exposition locale (dette auth)](https://app.notion.com/p/40075fb92d10818390f6dcceef89a75d) — model **A** (local organizer) with **trajectoire C** (authentication and TLS required before any Internet or multi-tenant hosting).

## What the Host exposes

| Surface | Behaviour if the process is reachable |
| --- | --- |
| Play'Up API | **No ASP.NET authentication or authorization** — all mapped competition, structure, stage, match endpoints are anonymous. |
| Media API | **Anonymous** `POST /api/media` (type/size allowlist) and public `GET /api/media/{id}/content` (long cache). |
| TLS / HSTS / CORS | Not configured in Host; local dev typically uses HTTP + Vite proxy. |
| Cross-site mutations | `POST`, `PUT`, `PATCH` and `DELETE` with `Sec-Fetch-Site: cross-site` are refused with **403**. See [Cross-site request refusal](#cross-site-request-refusal). |

Treating the Host as “safe because it is dev” is only valid when **only trusted local clients** can open a TCP connection to the listening address.

## Cross-site request refusal

The Host has no authentication. A page on another site can still cause the organizer's browser to send some state-changing requests. The Host therefore refuses a request when **both** of the following hold:

- the method is `POST`, `PUT`, `PATCH` or `DELETE`;
- the `Sec-Fetch-Site` header equals `cross-site` (comparison is case-insensitive).

The refusal is **403** `application/problem+json` with `status`, `title` and `correlationId`, and no `code`. It runs after correlation-id assignment and after status-code pages, and before any endpoint, including `POST /api/media`.

These requests are accepted:

| Signal | Behaviour |
| --- | --- |
| `Sec-Fetch-Site` absent | Accepted, including non-browser clients (curl, Host tests, Playwright API seed). |
| `same-origin`, `same-site`, `none` | Accepted. |
| `GET`, `HEAD`, `OPTIONS` | Accepted even when `Sec-Fetch-Site` is `cross-site`, so logos and other reads can be opened from another site. |
| Foreign `Origin` without `Sec-Fetch-Site` | Accepted. The Host does not decide from `Origin`. |

The Vite development proxy (`changeOrigin: true`) rewrites `Host` and forwards `Sec-Fetch-Site` unchanged, so a same-origin SPA call through Vite still arrives as `same-origin`.

### Known limits

This check is partial. It does **not** cover:

- **`same-site`**. Two ports of `localhost` are same-site. A page served on another local port sends `Sec-Fetch-Site: same-site`, which the Host accepts.
- **Vite development CORS**. `server.cors` is unset, so Vite's default allows other `localhost` / `127.0.0.1` / `*.localhost` origins. That CORS behaviour is outside this refusal.
- **Missing `Sec-Fetch-Site` on non-loopback HTTP**. A recent browser talking to the Host over HTTP on a LAN address or hostname may omit `Sec-Fetch-*`. The request can carry a foreign `Origin` and still be accepted.
- **Older browsers** that do not send `Sec-Fetch-Site`.
- **DNS rebinding**. Outside Development and Production, `AllowedHosts` is `*`. A rebound name can make a hostile page appear same-origin, so reads and writes are not refused by this check.

Authentication, TLS and a CORS policy for remote hosting remain out of scope; see [Explicitly not covered here](#explicitly-not-covered-here).

## Default listen URL

| Source | Typical value |
| --- | --- |
| `Properties/launchSettings.json` | `http://localhost:5287` |
| Rider / VS **PlayUp Host** run config | Uses launch profile (see [`.run/PlayUp Host.run.xml`](../../.run/PlayUp%20Host.run.xml)) |
| CI E2E (`e2e-integration`) | `http://127.0.0.1:5287` (scripted; not a production pattern) |

Overrides: `dotnet run --urls …`, `ASPNETCORE_URLS`, or IDE **applicationUrl** edits.

**Canonical local bind for day-to-day work:** loopback (`localhost` or `127.0.0.1`). The Vite dev server proxies to the Host; see [Play'Up Web README](../../src/PlayUp/web/README.md).

## Bind address vs `AllowedHosts` vs NAT / tunnel

These layers are **independent**. None of them replaces authentication or a firewall.

| Layer | What it controls | In this repository |
| --- | --- | --- |
| **Kestrel bind** (`--urls`, `ASPNETCORE_URLS`, `launchSettings` `applicationUrl`) | Which **network interfaces** accept TCP connections to the Host process | Default loopback; operator can bind `0.0.0.0` or `+` (scenario S3) |
| **`AllowedHosts`** (`appsettings*.json`) | Which HTTP **`Host` header** values the app accepts | Base `appsettings.json` → `"*"`; Development override → `localhost;127.0.0.1` only |
| **NAT / port forward / tunnel** (S4) | Whether clients **outside the LAN** can reach a listening port | **Not configured or detected by Host** — operator and network equipment |

A **Development startup warning** for non-loopback bind addresses signals that other interfaces *may* reach the anonymous API. It does **not** prove WAN or “Internet” exposure; that also depends on firewall rules, routing, and port forwarding.

## `AllowedHosts` by environment (AUD-0008-C / C2)

| File | Value | When it applies |
| --- | --- | --- |
| `appsettings.json` | `"AllowedHosts": "*"` | Base layer; overridden when an environment-specific file exists |
| `appsettings.Development.json` | `localhost;127.0.0.1` | `ASPNETCORE_ENVIRONMENT=Development` (typical IDE / `launchSettings`) |
| `appsettings.Production.json` | `127.0.0.1;localhost` | `ASPNETCORE_ENVIRONMENT=Production` (CI Host E2E, `dotnet run` without Development) |

**Future S6 (reverse proxy):** legitimate public hostnames must be added via configuration (environment-specific file or `AllowedHosts` env var) when a hosting model is arbitrated. Until then, Production defaults assume **loopback-only** Host access.

`AllowedHosts` filters HTTP `Host` headers; it does **not** stop anonymous API access when TCP is open, and it is **not** a substitute for TLS or authentication.

## Exposure scenarios

| ID | Scenario | Typical bind | Risk if untrusted clients can connect |
| --- | --- | --- | --- |
| S1 | Solo developer | `localhost` / `127.0.0.1` | Low — aligns with decision A |
| S2 | IDE compound Host + Web | launchSettings localhost | Low if URLs stay loopback |
| S3 | Club LAN / Wi‑Fi | `http://0.0.0.0:5287`, machine hostname, `*:port` | **High** — full read/write API + Media upload |
| S4 | Port forward / tunnel without auth | Public IP → dev Host | **Critical** — violates trajectoire C |
| S5 | Automated E2E | `127.0.0.1` in CI | Controlled; isolated Postgres + seed |
| S6 | Future hosted production | Reverse proxy + TLS (not in repo) | Requires **auth + TLS** product decision before go-live |

Scenarios **S3–S4** are **unsupported misuse** of the current Host: there is no API key, VPN integration, or firewall automation in this repository.

### Examples of risky overrides

```bash
# Binds all interfaces — any device on the LAN can call the API (S3)
dotnet run --project src/PlayUp/MyClub.PlayUp.Host --urls http://0.0.0.0:5287

# Same effect via environment
set ASPNETCORE_URLS=http://+:5287
```

Port forwarding from a home router to a machine running the Host without a gateway equates to **S4**.

## Development guardrails (lot C1)

These reduce accidental misconfiguration; they **do not** replace network isolation or future authentication.

| Measure | Effect |
| --- | --- |
| `appsettings.Development.json` → `AllowedHosts` | Restricts acceptable HTTP `Host` headers to `localhost` and `127.0.0.1` when `ASPNETCORE_ENVIRONMENT=Development`. Use a local override (same file, gitignored elsewhere) if you deliberately use another dev hostname. |
| Startup guard (`HostListenExposureGuard`) | **Development:** **Warning** on non-loopback listen URLs. **Production:** **Critical** + shutdown unless `PlayUp:Host:AllowNonLoopbackBind` is `true`. Does **not** claim WAN exposure without operator network context. |

### Production non-loopback bind (AUD-0008-C2)

When `ASPNETCORE_ENVIRONMENT` is **not** Development, the Host **stops** after startup if Kestrel listens on a **non-loopback** address, unless the operator explicitly opts in:

| Setting | Purpose |
| --- | --- |
| `PlayUp:Host:AllowNonLoopbackBind` (`false` in `appsettings.Production.json`) | Set to `true` only when accepting LAN bind without auth/TLS (interim misuse — not Internet-ready) |

A refused bind ends the process with exit code **1**, so scripts and service managers see a failure. The check runs once Kestrel has resolved its listen addresses: the port accepts connections for a brief moment before the Host stops.

Development keeps **warn-only** behaviour (no startup block).

## Container

In the [production stack](install-docker.md) the Host listens on all interfaces **inside its container**, because Docker forwards the published port to the container's network interface, not to its loopback. The stack therefore sets `PlayUp:Host:AllowNonLoopbackBind=true`, and the protection is the published address: `127.0.0.1:5290` accepts connections from this machine only. PostgreSQL has no published port.

Do not remove `127.0.0.1` from the `ports` entry: Docker would then publish the anonymous API on every interface, and on Linux its rules bypass the usual host firewall. Containers of the same stack can reach the application and the database.

## Related tooling

| Component | Network posture |
| --- | --- |
| **DevRunner** `DevDatabaseGuard` | Refuses reset unless DB name ends with `_dev`, host is loopback, and environment is not Production. |
| **Docker Compose** (`compose.yml`) | PostgreSQL published on `127.0.0.1:5432` only (this machine) — distinct from Host HTTP bind. |
| **Play'Up Web** | In development the browser talks to Vite; API calls go through the dev proxy to the Host URL you configure. A published Host serves the client itself ([publishing.md](publishing.md)). |

Database setup: [local-persistence.md](local-persistence.md).

## Explicitly not covered here

The following require **separate** product or security decisions (trajectoire C); they are **not** implemented in lot C1:

- ASP.NET Authentication / Authorization
- TLS termination, HSTS, certificate management in Host
- CORS policy for third-party SPAs
- Media upload authentication, quotas, malware scanning
- Automated firewall or Docker network policies

Report vulnerabilities through [SECURITY.md](../../SECURITY.md).
