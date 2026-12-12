# Student Fee & Due Ledger

A complete fee and due ledger for a multi-branch IT training institute. Cashiers enroll
students, receive payments with unique receipts, reverse mistaken payments, and reconcile a
per-branch daily collection. Administrators manage branches, programs and course fees.

All operations are performed from the React UI — no Postman or direct SQL is required.

---

## 1. Overview

- **Branches** are physical counters. Every payment is stamped with the branch that received it.
- **Programs** contain one or more **courses**, each with a whole-Taka fee that can change over time.
- A **student** enrolls in one program at one branch and picks one or more courses, with an
  optional percentage discount. Enrollment snapshots the fees, discount and payable amounts so
  later fee changes never affect an existing student.
- **Payments** are immutable, receipted records. They are never edited or deleted — mistakes are
  corrected with a **reversal** that keeps the original payment and restores the student's due.
- A **daily collection** report merges payments and reversals for a branch and Dhaka date.

The domain rules (rounding, receipt integrity, concurrency, timezone, reversal semantics) are
encoded and enforced on the backend. See [`DECISIONS.md`](./DECISIONS.md) for the reasoning.

---

## 2. Technology stack

| Layer     | Choice |
|-----------|--------|
| Backend   | C# / .NET 10 (ASP.NET Core Web API), EF Core 10, Npgsql |
| Database  | PostgreSQL 16 |
| Cache     | Redis 7 (StackExchange.Redis) |
| Frontend  | React 19 + TypeScript + Vite, React Router |
| Load test | Bash + curl + GNU xargs |

---

## 3. Repository structure

```text
student-fee-ledger/
├── backend/
│   └── src/StudentFeeLedger.Api/   # API project + EF migrations
├── frontend/                       # React + Vite app
├── loadtest/
│   └── concurrent-payments.sh      # concurrent payment / receipt-integrity test
├── docker-compose.yml              # Postgres + Redis for local development
├── .env.example                    # backend + infra environment variables
├── README.md
├── DECISIONS.md
└── AI_USAGE.md
```

---

## 4. Prerequisites

- .NET SDK 8 or later (developed on .NET 10)
- Node.js 20+ and npm
- Docker (for Postgres and Redis), or locally installed PostgreSQL 16 and Redis 7
- `dotnet-ef` CLI (only needed for manual migration commands):
  ```bash
  dotnet tool install --global dotnet-ef
  ```

---

## 5. Environment variables

The application reads configuration from the environment. Nothing is hardcoded in source.

### Backend

| Variable | Purpose | Example |
|----------|---------|---------|
| `ConnectionStrings__Postgres` | PostgreSQL connection string | `Host=localhost;Port=5432;Database=student_fee_ledger;Username=sfl;Password=sfl_password` |
| `ConnectionStrings__Redis` | Redis connection string | `localhost:6379` |
| `Frontend__ApiCorsOrigin` | Allowed frontend origin for CORS | `http://localhost:5173` |
| `ASPNETCORE_URLS` | Listen address (must be `:8080`) | `http://localhost:8080` |
| `Database__AutoMigrate` | Apply migrations on startup (default `true`) | `true` |

A copy of the required values is in [`.env.example`](./.env.example). For local development,
`backend/src/StudentFeeLedger.Api/appsettings.Development.json` provides matching defaults that
are overridden by environment variables in any other environment.

### Frontend

| Variable | Purpose | Example |
|----------|---------|---------|
| `VITE_API_URL` | Backend base URL used by the browser | `http://localhost:8080` |

Copy `frontend/.env.example` to `frontend/.env` to override. The default already points at
`http://localhost:8080`.

---

## 6. Database configuration

Start PostgreSQL and Redis with Docker Compose:

```bash
docker compose up -d
```

This starts:

- PostgreSQL 16 on `localhost:5432` with database `student_fee_ledger`, user `sfl`,
  password `sfl_password`, persistent volume `sfl_pg_data`.
- Redis 7 on `localhost:6379`, persistent volume `sfl_redis_data`.

> If your environment does not have the Compose plugin, run the containers directly:
> ```bash
> docker run -d --name sfl-postgres \
>   -e POSTGRES_USER=sfl -e POSTGRES_PASSWORD=sfl_password \
>   -e POSTGRES_DB=student_fee_ledger -p 5432:5432 postgres:16-alpine
> docker run -d --name sfl-redis -p 6379:6379 redis:7-alpine
> ```

Use a different host port if `5432`/`6379` are already taken, and point the connection string at it.

---

## 7. Database migrations

Migrations are committed under `backend/src/StudentFeeLedger.Api/Migrations`.

The API applies pending migrations automatically on startup (`Database:AutoMigrate=true`), so the
reviewer only needs to start the backend. To apply manually instead:

```bash
cd backend/src/StudentFeeLedger.Api
dotnet ef database update
```

To create a new migration after model changes:

```bash
cd backend/src/StudentFeeLedger.Api
dotnet ef migrations add <MigrationName> -o Migrations
```

---

## 8. Backend startup

```bash
# from repository root
docker compose up -d                # Postgres + Redis

cd backend/src/StudentFeeLedger.Api
dotnet restore
dotnet run                          # listens on http://localhost:8080
```

`dotnet run` uses `appsettings.Development.json` (local DB/Redis defaults) and applies migrations.
To run with explicit environment variables (e.g. non-default ports):

```bash
ConnectionStrings__Postgres="Host=localhost;Port=5432;Database=student_fee_ledger;Username=sfl;Password=sfl_password" \
ConnectionStrings__Redis="localhost:6379" \
ASPNETCORE_URLS="http://localhost:8080" \
dotnet run --no-launch-profile
```

Health check: `GET http://localhost:8080/health`.

---

## 9. Frontend startup

```bash
cd frontend
npm install
npm run dev                         # http://localhost:5173
```

Production build:

```bash
npm run build
npm run preview
```

---

## 10. Application URLs

| URL | Description |
|-----|-------------|
| http://localhost:8080 | Backend API |
| http://localhost:8080/health | Health probe |
| http://localhost:8080/openapi/v1.json | OpenAPI document (Development) |
| http://localhost:5173 | React frontend |

---

## 11. REST API

| # | Method | Endpoint | Description |
|---|--------|----------|-------------|
| 1 | POST | `/branches` | Create a branch (`{ name, code? }`, code auto-assigned if blank) |
| 2 | GET | `/branches` | List branches |
| 3 | POST | `/programs` | Create a program with courses (`{ name, courses:[{name,fee}] }`) |
| 4 | GET | `/programs` | List programs, courses and current fees |
| 5 | PATCH | `/courses/{courseId}` | Update a course fee (`{ fee }`) |
| 6 | POST | `/students` | Enroll a student |
| 7 | GET | `/students?search=` | Students with payable/collected/due (search name or mobile) |
| 8 | GET | `/students/{studentId}` | Complete student financial details |
| 9 | POST | `/students/{studentId}/payments` | Receive a payment (`{ amount, branchId, receivedAt?, idempotencyKey? }`) |
| 10 | POST | `/payments/{paymentId}/reversal` | Reverse a payment (`{ reason, reversedBranchId?, idempotencyKey? }`) |
| 11 | GET | `/branches/{branchId}/collections?date=YYYY-MM-DD` | Daily collection report |
| 12 | GET | `/branches/{branchId}/dues` | **Bonus:** branch due report grouped by program |

Errors use a consistent envelope:

```json
{ "error": { "code": "OVERPAYMENT", "message": "Payment amount 500 exceeds the current due of 300.", "details": { "amount": 500, "currentDue": 300 } } }
```

Key status codes: `400` invalid input, `404` not found, `409` already reversed / conflict,
`422` overpayment, `503` database unavailable.

---

## 12. Testing

### Manual acceptance walkthrough

1. **Setup** → create two branches and a program with 3 courses.
2. **Enroll** → add a student with a course selection and a discount; review the fee breakdown.
3. **Students** → search by name and mobile; open the student.
4. **Student detail** → receive a payment (see the receipt), then reverse it with a reason.
   Reverse the same payment again and confirm the UI shows "already reversed".
5. **Setup** → change a course fee; re-open the student and confirm the snapshot is unchanged.
6. **Daily Collection** → pick the branch and today's date; confirm payments and reversals appear
   and the net total is correct.

### Backend smoke check with curl

```bash
curl -s http://localhost:8080/health
curl -s http://localhost:8080/branches
```

### Concurrency and receipt integrity

Run the load test (see next section) — it asserts that overpayment is blocked, receipts are
unique and gap-free, and the due is never exceeded.

---

## 13. Load testing

### Tooling and script

[`loadtest/concurrent-payments.sh`](./loadtest/concurrent-payments.sh) uses `curl` with GNU `xargs`
to fire many payment requests at once. It creates its own branch, program and student, then:

- checks the HTTP status distribution,
- verifies receipts are unique, sequential and gap-free,
- confirms total collected never exceeds the due.

```bash
BASE_URL=http://localhost:8080 CONCURRENCY=50 DUE=10000 AMOUNT=1000 \
  ./loadtest/concurrent-payments.sh
```

Parameters: `CONCURRENCY` (parallel requests), `DUE` (student payable), `AMOUNT` (per request).

### Test environment

- Linux, .NET 10, PostgreSQL 16 (Docker), Redis 7 (Docker), API on `localhost:8080`.
- Single API instance, same machine as the client. Student due = 10,000; each request = 1,000.

### Results (measured)

| Metric | Value |
|--------|-------|
| Concurrency | 50 parallel requests |
| Wall-clock duration | 0.72 s |
| HTTP 200 (accepted) | 10 |
| HTTP 422 (overpayment rejected, by design) | 40 |
| Unexpected 5xx errors | 0 |
| Receipts issued | `0500000001` … `0500000010` (10 unique, 0 gaps) |
| Final ledger | payable 10,000 · collected 10,000 · due 0 |

### Observations

- Exactly the number of payments that fit within the due were accepted (10 × 1,000 ≤ 10,000);
  the rest were rejected with `422`. Collected never exceeded payable.
- Receipt numbers were contiguous with no duplicates or gaps even under full contention — the
  per-branch sequence is allocated inside the payment transaction while holding a row lock.
- Reversals are single-shot under concurrency (verified separately: 5 parallel reversals of one
  payment → one `200`, four `409`, one reversal row).
- The 40 rejections are expected business outcomes, not failures; the system error rate was 0.

> Note: gap-free, per-branch sequential receipts inherently serialize payment inserts within a
> branch. This is the deliberate trade-off for auditability — see `DECISIONS.md`.

---

## 14. Notes

- Times are stored in UTC (`timestamptz`) and every boundary/display uses `Asia/Dhaka` (UTC+6),
  independent of the server or browser timezone.
- Money is stored as whole Taka integers; discount rounding is half-up.
- No login is required, per the assignment. Authorization is listed as pre-production work in
  `DECISIONS.md`.
