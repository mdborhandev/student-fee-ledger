# Technical Decisions

This document records the decisions behind the Student Fee & Due Ledger, the assumptions made
where the assignment was open to interpretation, the trade-offs, and what would change before a
real production deployment.

---

## 1. Assumptions from unclear requirements

1. **No authentication.** The assignment states the system does not require login, so every UI
   action is unauthenticated. Roles (cashier/admin) are noted as pre-production work.
2. **Payments can be received at any branch.** A student enrolls at one branch, but may pay at
   any counter. Each payment stores the branch that *received* it, and that branch owns the
   receipt sequence.
3. **Reversal branch vs. report branch.** A reversal records the branch where it was performed
   (`ReversedBranchId`, taken from the currently selected branch), but it is always *reported* in
   the original payment's branch, as required by rule 5.6.3.
4. **Optional payment time is Dhaka wall-clock time.** When a cashier supplies a payment date/time
   it is interpreted as Asia/Dhaka; when omitted, the current UTC instant is used. A supplied time
   in the future is rejected (with a small 60-second tolerance for client clock skew).
5. **Enrollment snapshots**. The course fee, discount percentage, discount amount, per-course
   payable and total payable are frozen at enrollment. Program *names* are not snapshotted (the
   student list shows the current program name); only financial values are frozen.
6. **Discount distribution**. The total discount is computed on the total fee and rounded half-up.
   It is then distributed across courses with the largest-remainder method so per-course amounts
   are whole Taka and sum exactly to the total.
7. **Branch code**. A branch code is two digits and forms the first two digits of a receipt. It can
   be supplied by the admin or auto-assigned (01–99). This caps the system at 99 branches.
8. **Search semantics**. Student search is case-insensitive and matches either name or mobile
   (`ILIKE`).
9. **Reversal time is "now".** Cashiers do not back-date reversals; the reversal timestamp is the
   moment it is processed.

---

## 2. Money and rounding

- All monetary values are whole Taka **integers** (`int`), as required.
- Discount percentage is stored as `decimal(5,2)` and validated: 0–100 with at most two decimals.
- Total discount uses `Total Fee × Percentage / 100`, rounded half-up
  (`MidpointRounding.AwayFromZero`), e.g. `87.5 → 88`.
- Per-course discounts use the **largest-remainder** method: floor each exact per-course share, then
  hand out the remaining Taka to the largest fractional parts. This guarantees the per-course
  payables sum to the rounded total with no cents and no drift.

---

## 3. Redis usage and justification

Redis is used as a **cache-aside store for hot catalogue reads**:

- `GET /programs` (used heavily by the enrollment and setup pages) is cached for 5 minutes.
- `GET /branches` (used by the global branch selector on every page) is cached for 5 minutes.
- Writes that change the catalogue (create branch/program, update a course fee) **invalidate** the
  relevant cache key.

Justification: these endpoints are read on nearly every page but change rarely, so caching removes
repeated database round-trips without correctness risk. The cache is *not* the source of truth —
payments, dues and reports always read from PostgreSQL.

**Graceful degradation:** if Redis is unreachable, `CacheService` logs a warning and falls back to
an in-process `IMemoryCache`. If no Redis connection string is configured, Redis is skipped
entirely and only the in-memory cache is used. The app never fails because Redis is down.

---

## 4. Concurrency control strategy

The requirements demand correctness across **multiple app instances**, so all coordination is done
in PostgreSQL, never in process memory.

- **Per-student serialization.** Payment and reversal both begin by acquiring a row lock on the
  student: `SELECT * FROM "Students" WHERE "Id" = @id FOR UPDATE`. This prevents a payment and a
  reversal (or two payments) for the same student from interleaving, and guarantees the computed
  due is stable while it is validated and used.
- **Per-branch receipt allocation.** Issuing a receipt requires incrementing the branch's receipt
  counter, so the payment flow also locks the branch row: `... FROM "Branches" ... FOR UPDATE`.
- **Consistent lock ordering.** The payment path always locks the **student first, then the
  branch**. The reversal path locks only the student (it does not allocate a receipt). A single
  consistent order prevents lock cycles/deadlocks.
- **Database backstops.** A `UNIQUE` index on `Reversal.PaymentId` guarantees a payment can never
  have two reversals even if application logic is bypassed. A filtered `UNIQUE` index on
  `Payment.IdempotencyKey` (where not null) guarantees duplicate submissions can never create two
  payments.

Overpayment is checked against `currentDue` while the student lock is held, so two cashiers cannot
both pass the check and jointly overpay.

**Trade-off:** serializing payments per branch is intentional — gap-free sequential receipts cannot
be produced by independent workers without serialization somewhere. See section 5.

---

## 5. Receipt number generation strategy

Receipt numbers are exactly **10 digits**: `BB` (2-digit branch code) + `SSSSSSSS`
(8-digit per-branch sequence), e.g. `0100000001`.

The sequence lives on `Branch.LastReceiptSequence`. Inside the *same transaction* that inserts the
payment, the branch row is locked `FOR UPDATE`, the counter is incremented, and the receipt string
is built. Consequences:

- **Gap-free on success:** numbers are consumed in strict order.
- **No permanent consumption on failure:** because the increment is part of the payment
  transaction, a failed/rolled-back payment also rolls back the counter — no skipped numbers.
- **No reuse of reversed receipts:** reversals never touch the counter, so a reversed payment's
  receipt is retained forever and never re-issued.
- **Concurrency-safe:** the row lock serializes allocation across instances.

**Trade-off:** payments within a single branch are serialized on the branch row. At the target
volume (hundreds per minute) each transaction is short, so this is comfortable. A database
`SEQUENCE` was rejected because sequences do not roll back and can leave gaps on failure — which
the assignment explicitly treats as a possible fraud signal.

---

## 6. Transaction management

- Payment and reversal each run in a single explicit database transaction.
- The branch counter update + payment insert (and the student lock, payment read, reversal insert)
  commit atomically. `SaveChanges` writes all pending changes in one round-trip, then the
  transaction commits.
- On unique-constraint violations (concurrent duplicate idempotency key), the transaction rolls
  back and the existing record is returned, making the operation idempotent.
- The default retrying execution strategy is **not** enabled, because it is incompatible with
  user-initiated transactions. Retries are instead handled explicitly where safe (idempotency), and
  transient database failures surface as `503` to the client.

---

## 7. Time zone handling

- All timestamps are stored in UTC as `timestamptz`.
- `BangladeshTime` centralizes Asia/Dhaka conversion (UTC+6, no DST since 2009) with a fixed-offset
  fallback so it works even if the OS lacks tzdata. It never uses the server's local timezone.
- The daily collection report converts the requested Dhaka calendar date into a `[start, end)` UTC
  window and filters on it, so a report is correct regardless of where the server runs.
- The frontend formats every displayed timestamp with `Intl.DateTimeFormat` and an explicit
  `timeZone: "Asia/Dhaka"`, so the user's computer timezone cannot change what is shown.
- A supplied `receivedAt` is converted Dhaka→UTC on the client and validated against "now" on the
  server; future timestamps are rejected.

---

## 8. Error handling strategy

- A single `ExceptionHandlingMiddleware` produces one JSON envelope for all failures:
  `{ "error": { "code", "message", "details?" } }`.
- Business failures throw `ApiException` with a specific status and code:
  - `400` invalid input / invalid discount / future date,
  - `404` missing branch/student/payment,
  - `409` payment already reversed / idempotency conflict,
  - `422` overpayment (with amount and current due in `details`).
- `NpgsqlException` maps to `503 DATABASE_UNAVAILABLE`; anything unexpected maps to
  `500 INTERNAL_ERROR` (details are logged, not leaked to the client).
- The frontend wraps every request in an `ApiError` that carries `code`, `status` and message;
  every page renders errors in an inline `Alert`. Network failures produce a "server unavailable"
  message. A React `ErrorBoundary` prevents blank pages on unexpected render errors.

---

## 9. Idempotency / duplicate-action protection

- The UI disables the pay/reverse button while a request is in flight.
- On top of that, the client sends an **idempotency key** with each payment (kept stable across
  retries of the same intent, regenerated after success) and each reversal (regenerated each time
  the dialog opens).
- The server enforces idempotency: a payment with an already-seen key returns the original payment
  instead of creating a new one (backed by a unique index to survive races).
- Reversal is inherently once-only via the unique `Reversal.PaymentId`; a repeated submission with
  the same key returns the existing reversal, while a different request for an already-reversed
  payment returns `409`.

---

## 10. Testing approach

- Each domain rule was exercised against a live API during development: half-up rounding
  (`700 @ 12.5% → discount 88, payable 612`), 100% discount → 0 payable, future-date rejection,
  overpayment `422`, idempotent duplicate, single-shot reversal (`409` on repeat), cross-branch
  reversal reported under the original payment's branch, and fee-change snapshot stability.
- Concurrency was verified with a load script: 50 parallel payments against a 10,000 due produced
  exactly 10 successes and 40 `422`s, with a gap-free receipt range `…0001`–`…0010`; 5 parallel
  reversals produced one success and four `409`s with a single reversal row.

---

## 11. Changes required before production

- **Authentication & authorization**: add login, cashier vs. admin roles, audit of who did what.
- **Secrets management**: move connection strings and credentials out of env files into a secret
  store (Vault/SSM/etc.); never ship the dev defaults.
- **Transport security**: terminate TLS, disable plaintext HTTP, set HSTS.
- **Infrastructure**: managed PostgreSQL with backups/PITR and connection-pool limits; managed Redis
  with eviction policy; run multiple API instances behind a load balancer (the locking model already
  supports this).
- **Observability**: structured logs, metrics and tracing; alerting on receipt-sequence gaps,
  `422`/`5xx` rates, and database/Redis health.
- **Rate limiting & abuse protection** per client/branch.
- **Automated tests in CI**: unit tests for the financial calculator and integration tests
  (including a real-Postgres concurrency test) on every pull request.
- **Idempotency key retention policy**: purge old keys, and formalize per-endpoint keys.
- **Cache hardening**: circuit breaker around Redis, stampede protection, and explicit per-key
  invalidation instead of dropping the whole programs list.
- **Database constraints**: add `CHECK` constraints (amount > 0, discount 0–100) as defense in depth.
- **Accessibility & UX polish** and pagination for large student/collection lists.
