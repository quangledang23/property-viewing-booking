# Property Viewing Slots

A small full-stack booking system for 30-minute property-viewing slots. Sign in,
search a property's availability over a date range, and book a free slot. Built
as a time-boxed take-home: a solid, explainable foundation rather than
gold-plated production code.

- **Backend:** ASP.NET Core 8 Web API (C#), JWT auth. Pluggable storage:
  thread-safe **in-memory** (default, zero setup) or **PostgreSQL** (EF Core) for production
- **Frontend:** React + Vite, plain CSS
- **Tests:** xUnit, covering the booking business rules

---

## How to run

You need the [.NET 8 SDK](https://dotnet.microsoft.com/download) and
[Node.js 18+](https://nodejs.org/) — or just Docker for the containerised option.

### Everything in Docker (recommended)

Runs the whole stack — frontend (nginx) → backend (ASP.NET Core) → PostgreSQL —
with one command. Nginx serves the SPA and proxies `/api` to the backend, so
there is no CORS to configure and nothing to install locally.

```bash
docker compose up -d --build
# open http://localhost:5173
```

The backend applies EF Core migrations and seeds demo data on start-up. Sign in
with **demo@pb.com / demo123**. Tear down with `docker compose down` (add `-v` to
drop the database volume).

The rest of this section covers running the pieces directly for local development.

### Backend (API on http://localhost:5080)

```bash
cd backend
dotnet run --project PropertyViewing.Api
```

Swagger UI is available at `http://localhost:5080/swagger` while running.

### Frontend (dev server on http://localhost:5173)

```bash
cd frontend
npm install   # first time only
npm run dev
```

Then open the printed URL. Sign in with the seeded demo account:

> **demo@pb.com / demo123**

### Run the tests

```bash
cd backend
dotnet test
```

### Production mode with PostgreSQL (optional)

The app defaults to in-memory storage so it runs with no dependencies. To run
against a real database instead, start Postgres and run the API in the
`Production` environment:

```bash
# 1. Start only PostgreSQL (from the repo root)
docker compose up -d postgres

# 2. Run the API in Production, which selects the Postgres provider
cd backend
ASPNETCORE_ENVIRONMENT=Production dotnet run --project PropertyViewing.Api
```

On start-up the API **applies EF Core migrations automatically** and seeds the
demo users and properties, so it is usable immediately. The provider is chosen
by the `Database:Provider` setting (`InMemory` | `Postgres`) — set to `Postgres`
in `appsettings.Production.json` — and the connection string comes from
`ConnectionStrings:Postgres`.

Migrations live in `PropertyViewing.Api/Data/Migrations`. To add a new one:

```bash
cd backend/PropertyViewing.Api
dotnet ef migrations add <Name> --output-dir Data/Migrations
```

---

## Architecture overview

The backend follows a clean, three-layer separation: **Controllers → Services →
Repositories**. Controllers deal only with HTTP concerns (model binding, status
codes, reading the JWT). All business logic — slot alignment, business-hours
enforcement, and double-booking prevention — lives in `BookingService`, which
knows nothing about HTTP. Storage sits behind `IViewingRepository` /
`IUserRepository`, so the in-memory implementation could be swapped for a real
database without the service layer changing. Every dependency is registered in
the built-in DI container in `Program.cs` and injected via its interface, which
was a hard requirement of the brief — controllers ask for `IBookingService`,
never the concrete type.

That repository abstraction is what makes storage pluggable. `Program.cs` reads
`Database:Provider` and registers **either** the in-memory implementations
(default, singletons, zero setup) **or** the EF Core / PostgreSQL ones (scoped,
alongside an `AppDbContext`) — the services and controllers above are identical
in both cases. Domain data is modelled by `User`, `Property`, and `Booking`;
properties are a real catalogue exposed at `GET /api/properties` and used to
populate the search dropdown.

A few deliberate design decisions worth calling out. **The booking user is taken
from the JWT, never from the request body** (`CreateBookingRequest` has no
`UserId` field) — this prevents a client from booking on someone else's behalf.
**Double-booking is prevented atomically**: the repository keys bookings by
`(propertyId, startTime)` in a `ConcurrentDictionary` and uses `TryAdd`, so even
two simultaneous requests for the same free slot cannot both succeed — no
explicit locking required. **A per-user cap** (`Booking:MaxActiveBookingsPerUser`,
default 5, set 0 to disable) stops one account from hoarding every slot; only
*upcoming* bookings count, so the allowance frees up as viewings pass. "Now" is
read through .NET 8's `TimeProvider` so the rule is deterministically testable. The
same clock also **blocks booking slots in the past**. Business rules are kept as
pure, testable constants in `SlotRules`, shared by both the service and the tests
so they can never drift.

Users can **cancel** their own bookings (`DELETE /api/viewings/{id}`) — ownership
is checked against the JWT (403 otherwise), and the freed slot immediately becomes
bookable again. `GET /api/viewings/mine` lists a user's bookings; the frontend uses
it to highlight "your" slots and to drive cancellation. The JWT is kept in the
browser's `localStorage`, so a page refresh no longer forces a re-login (it is
dropped automatically once the token expires).

One small contract deviation, made for the UI's benefit: the search endpoint
returns *every* slot in business hours each tagged with an `isAvailable` flag,
rather than only the available ones. This lets the frontend render booked slots
greyed-out in place (as the brief's UI describes) instead of them silently
vanishing from the grid. Times are treated as UTC wall-clock throughout —
the exact time string a client sends is the slot it gets — which keeps booking
and search perfectly consistent without timezone surprises in a demo context.

---

## Next Steps

Things I would do next to take this from a solid foundation toward production:

### Concurrency & correctness
- In-memory mode guards double-booking with `ConcurrentDictionary.TryAdd`. The
  **PostgreSQL provider now enforces this at the database** with a **unique
  index on `(PropertyId, StartTime)`** (see the initial migration) — a second
  insert for the same slot fails with a 23505 unique-violation that the
  repository maps to a 409, so the guarantee holds across multiple app
  instances. Next step: layer in **optimistic concurrency** (row version) for
  updates such as rescheduling.
- Add **idempotency keys** on the booking endpoint so a retried request (e.g.
  after a dropped connection) cannot create or conflict with a duplicate booking.

### Security
- **JWT hardening:** the signing key currently lives in `appsettings.json` for
  demo convenience — move it to a secret store, add **key rotation**, and keep
  issuer/audience/lifetime validation (already enabled) under review.
- Enforce **HTTPS**, add **rate limiting** on `/auth/login` and the booking
  endpoint, hash passwords (they are seeded in plain text today), and add
  stronger **input validation** (model annotations / FluentValidation).
- The token is stored in `localStorage` for refresh-persistence, which is
  XSS-readable; a hardened setup would use an **httpOnly, Secure cookie** (with
  CSRF protection) or short-lived tokens plus a refresh flow.

### Architecture & performance
- A **real database** (EF Core + PostgreSQL) is now wired up as a production
  option; next would be connection resiliency, read replicas, and moving
  migrations into a deploy step rather than app start-up.
- Add **caching** for search results and **pagination** for large date ranges.
- **Cancellation** is implemented; **rescheduling** (and a dedicated "my bookings"
  page spanning all properties) would be the next booking-management features.
- Add **agent-facing views** (see all bookings across properties) and role-based
  authorization.
- Send **email confirmations / notifications** on booking, and add reminders.
