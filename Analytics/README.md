# Analytics Service

The Analytics service counts anonymous storefront traffic for the admin traffic dashboard: visits, unique visitors,
page views, the most viewed products, and what shoppers search for or ask the assistant. It is an ASP.NET Core
(.NET 10) minimal-API service with the same Clean Architecture layout as the other .NET services.

It is built to know as little as possible about visitors. It never stores an IP address, a user agent, a cookie, an
account id, an email, order data or a chat message. What is kept is a one-way hash per visitor and day, an opaque
per-tab session key, page paths, product ids and normalized search text.

## Table of contents

1. [Role in the system](#role-in-the-system)
2. [Privacy rules](#privacy-rules)
3. [HTTP API](#http-api)
4. [Data storage](#data-storage)
5. [How events become visits](#how-events-become-visits)
6. [Configuration](#configuration)
7. [Running locally](#running-locally)
8. [Tests](#tests)
9. [Known gaps](#known-gaps)

---

## Role in the system

| Aspect | Details |
|---|---|
| Service name | `analytics-service`; docker-compose service/container name `analytics` |
| Responsibility | Accept anonymous events from the storefront, group them into visits, and serve admin traffic reports |
| Datastore | PostgreSQL, database `analytics` |
| Messaging | none |
| Callers | The storefront through the gateway (`/analytics/**`). Host port `5138` (`ANALYTICS_PORT`) also reaches it directly |
| Dependencies | none (it does not call other services) |

The storefront sends the events (`Storefront/src/lib/analytics/tracker.ts`). The dashboard page (`/admin/traffic`)
reads the reports and joins them with units sold from Orders in the browser; this service knows nothing about orders.

## Privacy rules

- `visitor_hash` = HMAC-SHA256(daily salt, client IP + user agent), 32 bytes. The raw IP and user agent are discarded
  right after hashing. The salt changes every day (table `DailyVisitorSalts`), so a visitor cannot be followed across
  days. Unique visitors are therefore counted per day and summed over a period.
- Requests from known crawlers (a user agent matching the signature list, or no user agent at all) are answered `202`
  and not stored.
- Requests that carry an Admin token are answered `202` and not stored. The storefront also stops tracking when an
  Admin is signed in.
- Events older than 24 hours or more than 5 minutes in the future are dropped.
- `sessionKey` is a random 16 to 64 character string (`A-Z a-z 0-9 _ -`) generated per browser tab. It is not linked to
  a user.
- Paths are stored without query string or fragment (at most 300 characters). Search and assistant text is trimmed,
  lowercased and whitespace-collapsed (at most 200 characters). Nothing else from a chat is sent.
- Rows older than the retention period (13 months by default) are deleted by a daily background job.

## HTTP API

Base path: `/analytics`. Admin routes require the `Admin` role (see the admin area section of the root README).

| Method | Path | Auth | Purpose |
|---|---|---|---|
| POST | `/analytics/events` | none, rate limited | Ingest 1 to 20 events (`202 Accepted`) |
| GET | `/analytics/admin/traffic/summary` | Admin | `visits`, `uniqueVisitors`, `pageViews` for `from`..`to`; `compare=previous` adds the same figures for the previous equal period |
| GET | `/analytics/admin/traffic/page-views-series` | Admin | One point per store-time-zone day with visits and page views (zero-filled), `bucket=day` |
| GET | `/analytics/admin/traffic/top-products` | Admin | `productId` and `views`, most viewed first (`limit`, at most 50) |
| GET | `/analytics/admin/traffic/top-searches` | Admin | Most frequent normalized queries (by source and text) plus `zeroResultQueries` (`limit`, at most 50) |
| GET | `/analytics/admin/audit` | Admin | Audit entries, newest first (`page`, `pageSize`) |

`from` and `to` are whole days (`YYYY-MM-DD`) in the store time zone (`Store:TimeZone`).

### `POST /analytics/events`

```json
{
  "events": [
    { "type": "page_view", "occurredAt": "2026-12-02T10:15:00Z", "sessionKey": "0123456789abcdef0123456789abcdef", "path": "/products/3f2a0000-0000-0000-0000-000000000000" },
    { "type": "search", "occurredAt": "2026-12-02T10:16:00Z", "sessionKey": "0123456789abcdef0123456789abcdef", "query": "dragon", "resultCount": 3 }
  ]
}
```

`type` is `page_view`, `search` or `assistant`. Limits: 1 to 20 events and 64 KB per request. The endpoint answers:

| Status | When |
|---|---|
| `202` | Accepted, including requests that are dropped on purpose (bots, admins, old events) |
| `400` | Not JSON, or fewer than 1 or more than 20 events |
| `413` | Body larger than 64 KB |
| `429` | More than the rate limit from one client address |

The rate limit is a sliding window per client address: 60 requests per minute by default. The address comes from
`X-Forwarded-For` when the request arrived through the gateway (known proxies are cleared in this service).

Invalid individual events are dropped and do not fail the request, so a broken tracker can never break a page.

## Data storage

PostgreSQL, EF Core migrations in `Infrastructure/Persistence/Migrations` (applied at startup in Development).

| Table | Content |
|---|---|
| `Visits` | `VisitorHash`, `SessionKey`, `StartedAt`, `LastSeenAt`, `PageViewCount` |
| `PageViews` | `OccurredAt`, `VisitId`, `Path`, `ProductId` (parsed from `/products/{uuid}`) |
| `SearchQueries` | `OccurredAt`, `Source` (`search` or `assistant`), `QueryNormalized`, `ResultCount` |
| `DailyVisitorSalts` | One random salt per day |
| `AuditEntries` | Refusals recorded by the shared security library |

A fresh Postgres volume gets the database from `docker/postgres-init/analytics.sql`; on an existing volume the service
creates it when it starts in Development.

## How events become visits

Events are grouped by `(visitor hash, session key)`. A new visit starts after 30 minutes without activity, and a visit
that crosses midnight becomes two visits (the salt, and so the hash, changes at midnight). A repeat view of the same
path within a second is ignored by the storefront, as is a repeat of the same query within a minute.

Product views are counted per page-view event. Top searches are grouped by source and normalized text.

## Configuration

| Key | Default | Purpose |
|---|---|---|
| `Database:ConnectionString` | `Host=postgres;...;Database=analytics` | PostgreSQL (compose sets it) |
| `Analytics:RateLimit:PermitLimit` | `60` (`ANALYTICS_RATE_LIMIT_PER_MINUTE`) | Ingest requests per window per client address |
| `Analytics:RateLimit:WindowSeconds` / `SegmentsPerWindow` | `60` / `6` | Sliding window shape |
| `Analytics:Retention:Months` | `13` (`ANALYTICS_RETENTION_MONTHS`) | How long traffic is kept |
| `Analytics:Retention:JobIntervalHours` | `24` | How often the pruning job runs |
| `Jwt:Key`, `Jwt:Issuer`, `Jwt:Audience` | same as every service | Validates admin tokens |
| `Store:TimeZone` | `Europe/Bucharest` | Day boundaries for reports |
| `ANALYTICS_PORT` | `5138` | Host port |

The `ANALYTICS_*` keys are optional: compose has defaults. Add them to your own `docker/.env` to change them
(`docker/template.env` lists them).

## Running locally

```powershell
cd docker
docker compose up -d --build analytics api-gateway
```

Check it through the gateway:

```powershell
$body = '{"events":[{"type":"page_view","occurredAt":"' + (Get-Date).ToUniversalTime().ToString("o") + '","sessionKey":"k_test_session_0001","path":"/"}]}'
Invoke-WebRequest -Method Post -Uri http://localhost:5133/analytics/events -ContentType application/json -Body $body -UserAgent "Mozilla/5.0 (X11; Linux x86_64) Chrome/124.0" -UseBasicParsing
```

Expect `202`. A crawler user agent (for example `Googlebot/2.1`) is also answered `202` and not counted.

Demo traffic: `python scripts/seed-dev-data.py` writes 30 days of synthetic visits straight into the database (the
endpoint refuses events older than a day), and `--scale year` writes a year (about 180,000 visits and 550,000 page views).

## Tests

```powershell
dotnet test Analytics/UnitTests/UnitTests.csproj
dotnet test Analytics/IntegrationTests/IntegrationTests.csproj   # needs Docker (Testcontainers)
```

Unit tests cover event normalization, bot detection, the visitor hash, sessionization, the ingest handler and the
report handlers. Integration tests cover ingest through HTTP (privacy rules, bots, admin exclusion, rate limit, body
limits), the four reports, the admin access matrix (anonymous, Customer, legacy roles, Admin), the daily salt and the
retention job.

## Known gaps

- Collection is best effort: the storefront sends events with `keepalive` fetch and does not retry. Ad blockers can hide
  some visitors.
- Unique visitors are counted per day, so a period total can count the same person once per day.
- There is no per-visitor drill down by design.
- The service is reachable on its own port (`5138`) as well as through the gateway; admin routes are protected either way.
