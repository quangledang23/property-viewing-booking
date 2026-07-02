---
name: smoke-test
description: Run an end-to-end smoke test of the Property Viewing Slots API — start it, then exercise login, booking business rules (alignment, hours, double-booking, per-user cap) and search. Use to verify the backend works after changes, or to confirm the Docker stack is healthy.
---

# Smoke test — Property Viewing Slots API

Exercises the real HTTP surface and asserts the expected status codes. Use the
in-memory provider for a fast check, or the full Docker stack for an integration
check through the nginx proxy.

## Option A — in-memory (fast, no DB)

```bash
cd backend/PropertyViewing.Api
ASPNETCORE_ENVIRONMENT=Development Database__Provider=InMemory \
  ASPNETCORE_URLS=http://localhost:5080 dotnet run --no-launch-profile &
# wait until GET /api/properties returns 200
```

Then run the flow below against `http://localhost:5080`.

## Option B — full Docker stack (through nginx)

```bash
docker compose up -d --build   # frontend :5173 -> backend -> postgres
```

Run the flow against `http://localhost:5173` (calls go through the nginx `/api` proxy).

## The flow (assert the status in the comment)

```bash
BASE=http://localhost:5080   # or http://localhost:5173 for Docker

# login (expect 200 + token); bad password (expect 401)
TOKEN=$(curl -s -X POST $BASE/api/auth/login -H "Content-Type: application/json" \
  -d '{"email":"demo@pb.com","password":"demo123"}' | python -c "import sys,json;print(json.load(sys.stdin)['token'])")

AUTH=(-H "Authorization: Bearer $TOKEN" -H "Content-Type: application/json")
book(){ curl -s -o /dev/null -w "%{http_code}\n" -X POST $BASE/api/viewings "${AUTH[@]}" -d "{\"propertyId\":\"prop-101\",\"startTime\":\"$1\"}"; }

book 2026-08-03T10:00:00Z   # 201  valid
book 2026-08-03T10:00:00Z   # 409  double-booking (code SlotAlreadyBooked)
book 2026-08-03T10:15:00Z   # 400  not aligned
book 2026-08-03T20:00:00Z   # 400  outside hours
# booking without the Authorization header -> 401

# search: 10:00 should now be unavailable
curl -s "$BASE/api/viewings/search?propertyId=prop-101&from=2026-08-03&to=2026-08-03"
```

Also confirm the per-user cap: with `Booking__MaxActiveBookingsPerUser=2`, the
third distinct booking for one user returns **409** with `code: TooManyActiveBookings`.

## Cleanup

- In-memory: stop the `dotnet` / `PropertyViewing.Api` process.
- Docker: `docker compose down` (add `-v` to drop the DB volume).

Report a concise pass/fail table of the expected vs. actual status codes.
