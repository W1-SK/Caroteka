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

## Deployment notes

The API expects to run behind a reverse proxy. `/health/live` has no dependencies and is exempt from rate limiting. `/health/ready` queries the database and should not be public; restrict it in Nginx, for example:

```nginx
location = /health/ready {
    allow 10.0.0.0/8;
    deny all;
    proxy_pass http://caroteka_api;
}
```

See `.env.example` for the required configuration.

To promote an existing registered user to `Admin` without embedding credentials in config:

```sh
dotnet Caroteka.Api.dll admin grant --email admin@example.org
```

## Layout

```
backend/
  src/Caroteka.Domain/              entities and domain rules, no infrastructure dependencies
  src/Caroteka.Api/                 ASP.NET Core host and feature modules
  tests/Caroteka.Tests.Unit/        domain and architecture tests
  tests/Caroteka.Tests.Integration/ API tests against a real PostgreSQL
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
