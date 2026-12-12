# AI Usage

AI-assisted development was used on this project. This note records how it was used and how the
output was verified. All AI-assisted code was compiled, run against PostgreSQL and Redis, and
tested before it was accepted.

## Tool

- OpenCode (terminal AI coding assistant).

## Where it helped

- Scaffolding the EF Core entities/configuration, API controllers, DTOs and React pages.
- Drafting the test scripts and the initial documentation.
- Iterating on fixes after failures were observed in the running system.

## Verification

- Backend build and frontend type-check/build run clean.
- Live smoke, edge-case and concurrency tests executed against a real database.
- Load test with receipt-integrity assertions.
- Receipt numbering, lock ordering, timezone handling, idempotency and error handling were
  reviewed and adjusted rather than accepted as-is.

## AI output that was corrected

- The retrying EF execution strategy conflicted with explicit transactions; it was removed.
- An entity named `Program` collided with the entrypoint class; renamed to `TrainingProgram`.
- Redis `RedisValue` deserialization was ambiguous; cast to string explicitly.
- Naive per-course rounding drifted; replaced with largest-remainder allocation.
