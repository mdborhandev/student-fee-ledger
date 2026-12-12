# AI Usage

AI was used as a development assistant throughout this project. This file records where it helped,
what it got wrong, and how those issues were caught and corrected. The final design decisions,
review and verification were driven by the developer.

---

## 1. Tools used

- **OpenCode** (terminal AI coding agent) with a large language model, used for scaffolding,
  drafting code, and iterative fixes.
- AI was used interactively in the editor/terminal; no code was committed without being built and
  exercised against a running API and database.

---

## 2. Areas where AI was used

| Area | How AI helped |
|------|---------------|
| Requirements | Turned the assignment into a phased plan and a living `REQUIREMENTS.md`. |
| Domain model | Drafted entities, relationships and EF Core configuration (indexes, `timestamptz`, filtered unique indexes). |
| Financial logic | Drafted the discount/rounding calculator and the largest-remainder per-course split. |
| Concurrency | Proposed the row-lock strategy and receipt-counter design, which was then reviewed and hardened. |
| API | Generated controllers, DTOs, services and the error-handling middleware. |
| Frontend | Generated React pages, forms, the API client, branch context and styling; wired Dhaka formatting. |
| Tests | Wrote the smoke, concurrency, edge-case and load-test scripts. |
| Documentation | Helped draft README, DECISIONS and this file. |

All AI output was treated as a draft: it was compiled, run, and tested against PostgreSQL and
Redis before being accepted.

---

## 3. AI mistakes and how they were caught/fixed

These are concrete examples of AI-generated errors found during development:

1. **Retrying execution strategy conflicts with explicit transactions.**
   The initial EF Core setup enabled `EnableRetryOnFailure()`. At runtime, the first payment failed
   with *"The configured execution strategy 'NpgsqlRetryingExecutionStrategy' does not support
   user-initiated transactions."*
   **Fix:** removed the retrying strategy. Transactions are explicit and correctness is protected by
   row locks + unique constraints; transient failures surface as `503` instead of being retried
   inside a user transaction.

2. **Entity name collided with the entrypoint class.**
   An entity named `Program` clashed with the generated top-level `Program` class, causing a compile
   error.
   **Fix:** renamed the entity to `TrainingProgram` (table `Programs`) and updated all references.

3. **Redis deserialization ambiguity.**
   Calling `JsonSerializer.Deserialize` on a `RedisValue` produced a compile-time ambiguity.
   **Fix:** converted the `RedisValue` to `string` explicitly before deserializing, and guarded null.

4. **Incomplete DTO mapping.**
   The payment DTO initially omitted `StudentId`, which the ledger UI needs.
   **Fix:** added the field and mapped it from the entity.

5. **Per-course discount drift.**
   A naive per-course discount split rounded each course independently and could make the course
   totals disagree with the rounded total by a Taka.
   **Fix:** switched to the largest-remainder method so per-course payables always sum to the total.

Each of these was surfaced by compiling, running, and hitting the affected flow — not by trusting
the generated code.

---

## 4. Verification performed by the developer

The developer ran and checked, not merely generated:

- Full backend build and frontend type-check/build.
- A live smoke test covering enrollment math, snapshots, search, payments, idempotency,
  overpayment, reversal and reversal conflict.
- Concurrency tests: 50 parallel payments against a 10,000 due (10 accepted / 40 rejected, gap-free
  receipts) and 5 parallel reversals of one payment (one success, four `409`).
- Edge cases: half-up rounding (`87.5 → 88`), 100% discount → 0 payable, future-date rejection,
  cross-branch reversal reported under the original payment's branch.
- A concurrency load test with receipt-integrity assertions (`loadtest/concurrent-payments.sh`).

The developer reviewed and adjusted the receipt-number scheme, lock ordering, error codes,
timezone handling and idempotency behavior before accepting them.

---

## 5. Prompting approach

- Work was broken into phases (requirements → backend domain → financial logic → API →
  concurrency → frontend → docs → tests).
- Prompts stated constraints explicitly (whole-Taka integers, 2-digit branch code + 8-digit
  sequence, UTC storage with Dhaka display, gap-free receipts, multiple instances, no auth).
- AI output was validated with the compiler, the running API, and dedicated test scripts; failures
  were fed back and re-verified.
