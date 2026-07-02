---
name: db-migrate
description: Add, apply, or inspect EF Core migrations for the Postgres provider of Property Viewing Slots. Use when a model (User, Property, Booking) or the AppDbContext changes, or when setting up the database.
---

# EF Core migrations — Property Viewing Slots

Migrations apply only to the **Postgres** provider (in-memory needs none).
The design-time factory (`Data/AppDbContextFactory.cs`) lets `dotnet ef` build
the model with no running app or live DB.

## Prerequisites

`dotnet-ef` must be on PATH. If `dotnet ef` is "command not found":

```bash
export PATH="$PATH:$HOME/.dotnet/tools"        # tool is installed globally
# or install: dotnet tool install --global dotnet-ef
```

Run all commands from `backend/PropertyViewing.Api`.

## Add a migration (after changing a model or AppDbContext)

```bash
cd backend/PropertyViewing.Api
dotnet ef migrations add <DescriptiveName> --output-dir Data/Migrations
```

Then review the generated `Up`/`Down` in `Data/Migrations/` — in particular the
unique index on `Bookings (PropertyId, StartTime)` that enforces no double-booking.

## Apply migrations

You usually don't need to apply manually: the app runs `db.Database.Migrate()`
on start-up in Production. To apply by hand against a running Postgres:

```bash
docker compose up -d postgres
POSTGRES_CONNECTION="Host=localhost;Port=5432;Database=property_viewing;Username=postgres;Password=postgres" \
  dotnet ef database update
```

## Inspect / undo

```bash
dotnet ef migrations list          # what exists / is applied
dotnet ef migrations remove        # drop the last (unapplied) migration
```

## Guardrails
- Never edit an already-applied migration; add a new one instead.
- Keep the migration and `AppDbContextModelSnapshot.cs` committed together.
- `DateTime` fields are stored as `timestamptz`; keep booking times `DateTimeKind.Utc`.
