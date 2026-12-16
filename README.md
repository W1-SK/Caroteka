# Čarotéka Backend

REST API for Čarotéka, a D&D 5e (2014 rules) companion: compendium, characters and campaigns.

Built as a modular monolith on ASP.NET Core and PostgreSQL.

## Requirements

- .NET SDK 10 (pinned in `global.json`)
- Docker (integration tests start PostgreSQL through Testcontainers)

## Build and test

```sh
dotnet tool restore
dotnet build backend/Caroteka.slnx
dotnet test --solution backend/Caroteka.slnx
```

Tests run on Microsoft.Testing.Platform, so the solution is passed with `--solution`.

Integration tests need a running Docker daemon. Tests that touch the database share one `postgres:17.12-alpine` container per test run (Testcontainers), apply EF Core migrations once and reset data with Respawn before each test. Without Docker those tests fail with an explicit error instead of being skipped. Tests that need no database run against the same API host with an unreachable connection string.

New migrations are created with the local tool and need no database:

```sh
dotnet ef migrations add <Name> --project backend/src/Caroteka.Api --output-dir Infrastructure/Persistence/Migrations
```


```sh
UPDATE_OPENAPI_SNAPSHOT=1 dotnet test --solution backend/Caroteka.slnx
```

API docs (`/scalar/v1`, `/docs`, `/openapi/v1.json`) are served only when `ApiDocs:Enabled` is true, which is the default in Development.

## Running locally

1. Start PostgreSQL 17 (any instance works; this one is disposable):

   ```sh
   docker run -d --name caroteka-db -p 5432:5432 \
     -e POSTGRES_USER=caroteka -e POSTGRES_PASSWORD=caroteka -e POSTGRES_DB=caroteka \
     postgres:17.12-alpine
   ```

2. Store the development settings as user secrets (shared by the API, the admin CLI and the importer):

   ```sh
   dotnet user-secrets --project backend/src/Caroteka.Api set "ConnectionStrings:Default" \
     "Host=localhost;Port=5432;Database=caroteka;Username=caroteka;Password=caroteka"
   dotnet user-secrets --project backend/src/Caroteka.Api set "Jwt:Secret" "$(openssl rand -base64 48)"
   ```

3. Apply the migrations. The API never migrates on startup; the schema is always changed explicitly:

   ```sh
   dotnet ef database update --project backend/src/Caroteka.Api \
     --connection "Host=localhost;Port=5432;Database=caroteka;Username=caroteka;Password=caroteka"
   ```

4. Import the compendium (see below), then run the API on `http://localhost:5080`:

   ```sh
   dotnet run --project backend/src/Caroteka.Api
   ```

   API docs are at `http://localhost:5080/scalar/v1`, health at `/health/live` and `/health/ready`.

## Importing the compendium

`Caroteka.Importer` loads D&D 5e 2014 content into PostgreSQL. It is idempotent (upsert by key and language), runs in a single transaction and never touches homebrew rows. The source data is not part of this repository.

```sh
# Public deployments: SRD 5.1 records only, optionally with a Czech SRD translation.
dotnet run --project backend/src/Caroteka.Importer -- --scope srd --data-5etools /path/to/5etools/data [--cs-srd-path /path/to/cs-srd]

# Private instance: all 2014 content plus the Czech data set.
dotnet run --project backend/src/Caroteka.Importer -- --scope full --data-5etools /path/to/5etools/data --data-cs /path/to/cs-data
```

Add `--dry-run` to parse and validate everything without a database. The connection string comes from `ConnectionStrings__Default` or the API user secrets; `--connection` also works but leaves the password in the shell history. 2024 sources are always skipped. A `--scope full` database is for private instances only; public deployments import `--scope srd` and keep `Compendium:SrdOnly` on.

Every import also renders the Markdown `description` of each record from its stored 5e.tools data. References become links of the form `/{collection}/{id}` only when the target was imported too; text of an SRD record links only to SRD records, and other references stay plain text (the import report lists them). To re-render the descriptions of the official records after a renderer change without the source files:

```sh
dotnet run --project backend/src/Caroteka.Importer -- render-descriptions [--dry-run]
```

It reads the database in batches, rebuilds the link targets from the stored records and writes only the descriptions that changed; `--dry-run` only reports how many would change. Homebrew rows are never touched.

## Bootstrapping the first Admin

Registration grants only `Player`. To promote a registered user to `Admin` without putting credentials in config, run the API binary with the `admin grant` command against the same database:

```sh
# local development (reads the user secrets)
DOTNET_ENVIRONMENT=Development dotnet run --project backend/src/Caroteka.Api -- admin grant --email admin@example.org

# deployment (reads ConnectionStrings__Default from the environment)
dotnet Caroteka.Api.dll admin grant --email admin@example.org
```

Further roles (`DungeonMaster`, `Admin`) are then managed through `PUT`/`DELETE /api/v1/admin/users/{id}/roles/{role}`.

## Configuration

Settings come from `appsettings.json`, `appsettings.{Environment}.json`, user secrets (Development only) and environment variables (`Section__Key`). Invalid or missing required values stop the API at startup.

| Setting | Default | Notes |
|---|---|---|
| `ConnectionStrings:Default` | — | Required. |
| `Jwt:Secret` | — | Required, at least 32 bytes. Never in a committed file. |
| `Jwt:Issuer`, `Jwt:Audience` | `caroteka` | |
| `AllowedHosts` | `localhost` | Public host name(s), `;`-separated. |
| `Cors:AllowedOrigins` | none (Development: `http://localhost:5173`, `:3000`) | Exact origins; `https://` only outside Development. |
| `ForwardedHeaders:KnownProxies` / `KnownNetworks` | none | IP addresses / CIDR networks of the reverse proxy. Required outside Development unless `ForwardedHeaders:DirectExposure=true`. |
| `Compendium:SrdOnly` | `true` (Development: `false`) | Serve only SRD 5.1 records. Keep on for any public deployment. |
| `Compendium:DefaultLanguage` | `cs` | `cs` or `en`; used when a request has no `language`. |
| `Auth:AccessTokenMinutes` | `15` | JWT lifetime. Tokens are also invalidated early by a password/email change or a role revocation. |
| `Auth:RefreshTokenDays` / `Auth:FamilyMaxDays` | `7` / `30` | Per-token lifetime / absolute session cap. |
| `Auth:LockoutMaxAttempts` / `Auth:LockoutMinutes` | `5` / `15` | Failed logins before a temporary lockout. |
| `Auth:CleanupIntervalHours` | `6` | Pruning of expired and revoked refresh tokens. |
| `Auth:RefreshCookie:SameSite` | `Strict` | `Strict`, `Lax` or `None`. Use `None` only when the frontend is on a different site than the API. |
| `Auth:PasswordHashing:MemoryKiB` / `Iterations` / `Parallelism` | `19456` / `2` / `1` | Argon2id cost (OWASP minimum, enforced outside Development/Testing). Raising them rehashes passwords on the next login. |
| `Auth:PasswordHashing:MaxConcurrency` | `4` | Parallel hash computations; bounds memory use under a login flood. |
| `Auth:PasswordHashing:QueueTimeoutSeconds` | `10` | Longest wait for a free hashing slot (1–60); after that the request gets `503` with `Retry-After: 5`. |
| `RateLimiting:Global` / `Auth` / `Join` | `300` / `10` / `5` per `60` s | `PermitLimit` and `WindowSeconds`, per client IP. |
| `RequestLimits:MaxRequestBodyBytes` | `1048576` (1 MB) | Largest request body accepted by Kestrel (1 B – 30 MB, validated at startup); larger bodies get `413`. Character (512 KB), spellbook (256 KB) and custom spell (64 KB) writes use their own fixed limits instead, whatever this value is: their `[RequestSizeLimit]` replaces the global limit for that request, so lowering this setting does not lower them. |
| `ApiDocs:Enabled` | `false` (Development: `true`) | Serves `/openapi/v1.json`, `/scalar/v1` and `/docs`. |

See `.env.example` for a production environment file.

## Deployment notes

The API expects to run behind a reverse proxy. `/health/live` has no dependencies and is exempt from rate limiting. `/health/ready` queries the database and should not be public; restrict it in Nginx, for example:

```nginx
location = /health/ready {
    allow 10.0.0.0/8;
    deny all;
    proxy_pass http://caroteka_api;
}
```

Keep Nginx `client_max_body_size` at or below `RequestLimits:MaxRequestBodyBytes` (the Nginx default `1m` matches the API default), so oversized bodies are rejected at the proxy.

Migrations are applied before a new version starts, with `dotnet ef database update` or an EF Core migration bundle (`dotnet ef migrations bundle`).

## Layout

```
backend/
  src/Caroteka.Domain/              entities and domain rules, no infrastructure dependencies
  src/Caroteka.Api/                 ASP.NET Core host and feature modules
  src/Caroteka.Importer/            CLI importer for compendium data
  tests/Caroteka.Tests.Unit/        domain and architecture tests
  tests/Caroteka.Tests.Integration/ API tests against a real PostgreSQL
  docs/openapi.yaml                 generated API contract (snapshot-tested)
```

Package versions are managed centrally in `backend/Directory.Packages.props`. Builds treat warnings as errors, including NuGet audit findings for known vulnerable packages when vulnerability data is available from the package source.

## Feature modules

Each module lives in `backend/src/Caroteka.Api/Features/<Module>/` and is registered explicitly with an `Add<Module>Module()` extension called from `Program.cs`.

One file per use case, e.g. `Features/Characters/CreateCharacter.cs`, containing:

- the request record,
- its FluentValidation validator (picked up automatically and run by a global action filter, failures return 422),
- a sealed handler class registered in DI that works directly with `ApplicationDbContext`,
- the response DTO.

Reads use `AsNoTracking()` with a projection to the DTO. Writes load the domain entity, call a domain method and save. Business rule violations throw `DomainException` (422); missing or foreign private resources throw `NotFoundException` (404); permission failures throw `ForbiddenException` (403). Controllers stay thin and only translate HTTP to handler calls.

List endpoints accept `PageQuery` (or a subclass) and return `PagedResult<T>`.
