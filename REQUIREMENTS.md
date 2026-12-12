# Student Fee and Due Ledger — Project Requirements

> Source: ONNOROKOM PROJUKTI LIMITED — Software Engineer Take-Home Assignment.
> This file is the single source of truth for building the project with one or more AI agents.
> Every AI working on this repo MUST read this file first and obey the mandatory rules in section 7.

---

## 1. Goal

Build a complete **Student Fee and Due Ledger** system for a multi-branch IT training institute:

- Backend (C# / .NET 8+)
- Frontend (React 18+)
- PostgreSQL database
- Redis integration
- Cashiers and admins do everything through the UI (no Postman, no direct SQL required)
- Public GitHub repo with `backend/`, `frontend/`, `README.md`, `DECISIONS.md`, `AI_USAGE.md`

If a requirement is unclear, make a reasonable decision and record it in `DECISIONS.md` with the reason.

---

## 2. Domain Model (the mental model every AI must share)

- **Branch**: a physical location. Payments belong to the branch where they are received.
- **Program**: a training offering, e.g. "Web Development - Spring 2027 Batch". Contains one or more **Courses**.
- **Course**: belongs to a program. Has a **fee** (whole Taka) that can change over time.
- **Student**: enrolls in ONE program at ONE branch, selects 1+ courses from that program, and gets a percentage discount (0–100, max 2 decimals).
- **Enrollment**: the immutable financial snapshot for a student — original course fees, discount %, discount amount, payable per course, total payable. Fee changes later MUST NOT change this snapshot.
- **Payment**: a receipted, immutable money-in record tied to a student + receiving branch. Never deleted, never edited.
- **Reversal**: a record that cancels a payment (references it, needs a reason, has its own timestamp + branch). A payment can be reversed only once. Reversed payments still count as "not collected".

Money is stored as **whole Taka integers**.

---

## 3. Technology Stack

| Layer     | Requirement |
|-----------|-------------|
| Backend   | C#, .NET 8 or later; ORM of choice (EF Core recommended) |
| Frontend  | React 18+, TypeScript or JavaScript; UI library of choice |
| Database  | PostgreSQL |
| Cache     | Redis (must be used for something meaningful; justify in `DECISIONS.md`) |
| Backend host | `http://localhost:8080` |
| Config    | Env vars for PostgreSQL conn string, Redis conn string, frontend API URL — never hardcode |

---

## 4. Required Repository Structure

```text
project-root/
├── backend/
├── frontend/
├── README.md
├── DECISIONS.md
└── AI_USAGE.md
```

---

## 5. Required UI Screens

### 5.1 Global
- **Branch dropdown at the top** on every page. Current branch is selected here.
- Every payment is associated with the selected branch.
- No login required.
- All dates/times displayed in **Asia/Dhaka (UTC+6)** regardless of the user's machine timezone.
- Clear, user-facing error messages. Never a blank page. Never console-only errors.

### 5.2 Setup Page (Admin)
- Create branches.
- Create programs.
- Add multiple courses to a program (with a fee each).
- Set a fee per course.
- Update an existing course fee.

### 5.3 Student Enrollment Page
Form fields: student name, mobile number, branch, program, 1+ selected courses, discount percentage.
After save, display:
- course-wise fee
- discount amount
- payable amount per course
- total payable amount

### 5.4 Student List Page
Show: name, mobile, program, total payable, total collected, current due.
Search by student name and by mobile number.

### 5.5 Student Details Page
- **Enrollment info**: selected courses, original fees, discount %, discount amount, payable per course, total payable.
- **Payment summary**: total payable, total collected, current due.
- **Payment history**: receipt number, amount, date/time, receiving branch, status (for payments AND reversals).
- **Receive payment form**: amount + optional payment date/time. Generates a receipt on success.
- **Reverse button** beside each payment: requires a reason, processes reversal, prevents re-reversal.

### 5.6 Daily Collection Page
- Select branch + date.
- Show payment and reversal transactions for that branch and date.
- Supports daily cash reconciliation.

---

## 6. Required REST API

Base URL: `http://localhost:8080`

| # | Method | Endpoint | Description |
|---|--------|----------|-------------|
| 1 | POST | `/branches` | Create a branch |
| 2 | GET | `/branches` | Get all branches |
| 3 | POST | `/programs` | Create a program with its courses |
| 4 | GET | `/programs` | Get all programs, courses, current fees |
| 5 | PATCH | `/courses/{courseId}` | Update a course fee |
| 6 | POST | `/students` | Enroll a student |
| 7 | GET | `/students` | Get all students with due amounts |
| 8 | GET | `/students/{studentId}` | Complete student financial details |
| 9 | POST | `/students/{studentId}/payments` | Receive a student payment |
| 10 | POST | `/payments/{paymentId}/reversal` | Reverse a payment |
| 11 | GET | `/branches/{branchId}/collections?date=YYYY-MM-DD` | Daily collection report |

Bonus (optional): branch due report endpoint (section 9.1).

---

## 7. MANDATORY Business Rules (do not violate)

### 7.1 Financial calculations
1. Store all money as **whole Taka integers**.
2. Discount percentage: 0–100, **max 2 decimal places**.
3. `Total Discount = Total Fee × Discount Percentage / 100`.
4. Round discount to nearest whole Taka; **round .5 upward** (e.g. `87.5 → 88`).
5. Payable = Total Fee − Total Discount.
6. `Due = Total Payable − Sum of Non-Reversed Payments`.
7. Reject payment if amount > current due.
8. Overpayment returns **HTTP 422**.

### 7.2 Fee changes
- Course fees may change later, but existing enrollments keep their snapshot (original fee, discount %, discount amount, payable, due).
- Use the fee that was active **at enrollment time**.

### 7.3 Concurrent payments
- Multiple cashiers may pay the same student simultaneously.
- Combined payments must never exceed current due.
- Use **database-level concurrency control** (row locks / SELECT FOR UPDATE / serializable tx), NOT only application locks.
- Must support multiple app instances (no in-memory-only locking).
- Payment and reversal on the same student must not run concurrently.

### 7.4 Receipt numbers
- Exactly **10 digits**.
- Identify the branch.
- Sequential within the branch.
- Never duplicated, **never skipped**.
- Correct under concurrent payments.
- A failed payment must NOT permanently consume a number.
- A reversed payment must NOT release its number; numbers are never reused.

> Missing receipt numbers are treated as possible fraud. Design for gap-free sequences on successful commits.

### 7.5 Payment reversal
- Payments are immutable: no delete, no edit, no amount change.
- Reversal must: reference original payment, require a reason, preserve original, record reversal date/time + reversal branch, restore due.
- A payment can be reversed only **once**.
- Re-reversing an already reversed payment returns **HTTP 409**.

### 7.6 Daily collection report
- Payment counts on its `receivedAt` date.
- Reversal counts on its **reversal** date (not the payment date).
- A reversal appears in the **original payment's branch** report.
- Reversing a past-day payment on a later day must NOT change the previous day's report.
- Dates computed in **Asia/Dhaka (UTC+6)**, independent of server local timezone.
- Reject a **future** `receivedAt`.

### 7.7 Concurrent reversal protection
- No concurrent payment/reversal operations on the same student, across multiple instances.
- Enforce in the database, not only in the app.

### 7.8 UI duplicate-action protection
- Double-clicking pay/reverse must not create duplicates.
- Disable/protect the button while a request is in flight.
- Enforce duplicate-submission protection on the **backend** too (idempotency).

### 7.9 Date/time display
- Always show Asia/Dhaka time; user machine timezone must not affect display.

### 7.10 Error handling
Handle at minimum: overpayment, invalid input, invalid discount %, duplicate payment submission, duplicate reversal request, payment already reversed, server unavailable, DB/connection failure, invalid branch/student selection.
- Never a blank page.
- Never console-only errors.

---

## 8. Backend Technical Requirements Checklist

- [ ] `.NET 8+` Web API, listens on `http://localhost:8080`.
- [ ] PostgreSQL via ORM; migrations checked into repo.
- [ ] Redis wired in with a documented, real purpose (e.g. cache programs/branches, rate-limit/idempotency keys, report cache with invalidation).
- [ ] Env vars: PostgreSQL conn string, Redis conn string, frontend API URL.
- [ ] Central exception handling → consistent JSON error shape + proper status codes.
- [ ] Input validation (discount % range + decimals, positive amounts, future date rejection, etc.).
- [ ] DB-level row locking for payment/reversal per student.
- [ ] Gap-free-per-attempt receipt numbering under concurrency.
- [ ] Idempotency for payment and reversal to survive double-submit.
- [ ] Health endpoint (recommended) and CORS for frontend origin.
- [ ] Daily collection query honoring Asia/Dhaka boundaries.

---

## 9. Bonus (Optional)

### 9.1 Branch Due Report
- All students at a branch, total due, grouped by program with per-program due. Design your own endpoint (e.g. `GET /branches/{branchId}/dues`).

### 9.2 Load Testing
- Script that hammers concurrent payments on one student.
- Document in `README.md`: tool, environment, concurrency, duration, results, error rate, observations.

---

## 10. Deliverable Documents

### 10.1 README.md must cover
Project overview; tech stack; prerequisites; env vars; DB config; Redis config; migration steps; backend start; frontend start; app URLs; test instructions; load test instructions + results (if done). A reviewer must be able to run it by following the README.

### 10.2 DECISIONS.md must cover
Assumptions from unclear requirements; reasons per decision; trade-offs; Redis usage + justification; concurrency control strategy; receipt-number strategy; transaction management; timezone handling; error-handling strategy; changes needed before production.

### 10.3 AI_USAGE.md must cover
AI tools used; areas where used; errors/incorrect suggestions AI made; how those errors were found; how results were verified and corrected.

---

## 11. Git / Submission Rules
- Public GitHub repo, own account.
- Both `backend/` and `frontend/` present.
- Commit regularly with meaningful history. **No single final commit.**
- Keep the assignment PDF private (never publish it).
- Deadline: **12 December 2026, 11:59:59 PM (Bangladesh Time)**. Evaluation uses the repo state at that moment; later pushes ignored.

---

## 12. Suggested Implementation Phases (for parallel AI work)

> Each phase lists deliverables + acceptance checks. An AI should only claim a phase when its acceptance checks pass.

### Phase 0 — Scaffolding
- Repo layout, backend solution, frontend app, docker-compose for Postgres + Redis, `.env.example`, README skeleton.
- **Accept:** `docker compose up` yields healthy PG + Redis; backend boots on :8080; frontend boots.

### Phase 1 — Data model + migrations
- Tables/entities: Branch, Program, Course (with fee history or current fee), Student, Enrollment, EnrollmentCourse (snapshot), Payment, Reversal.
- **Accept:** migrations apply cleanly; snapshot fields exist and are immutable-by-design.

### Phase 2 — Setup APIs + UI
- Branch create/list; Program create (with courses)/list; course fee PATCH.
- **Accept:** setup page performs all four operations end-to-end via API. Contract tests green.

### Phase 3 — Enrollment
- `POST /students` with course selection + discount; compute snapshot (discount rounding half-up).
- **Accept:** enrollment response shows per-course fee, discount, payable, total; invalid discount rejected; fee change afterward does not alter snapshot.

### Phase 4 — Student list + details reads
- `GET /students`, `GET /students/{id}` with payable/collected/due.
- **Accept:** search by name/mobile works; amounts match hand-computed fixtures.

### Phase 5 — Payments (concurrency + receipts)
- `POST /students/{id}/payments` with locking, overpayment 422, idempotency, gap-free receipt numbering.
- **Accept:** parallel payments never exceed due; no duplicate receipts, no skips on success; failed payment frees no-op number (doesn't consume).

### Phase 6 — Reversals
- `POST /payments/{id}/reversal` with reason, once-only, 409 on re-reverse, due restored, lock per student.
- **Accept:** concurrency test passes; history shows reversal with its own timestamp/branch.

### Phase 7 — Daily collection + timezone
- `GET /branches/{id}/collections?date=` merging payments + reversals by Asia/Dhaka date; reversal on original branch.
- **Accept:** past-day report unchanged after later reversal; future `receivedAt` rejected.

### Phase 8 — UI polish + duplicate protection + error surfaces
- Disable buttons in flight; toasts/error banners everywhere; timezone-correct display; empty/error states (no blank page).
- **Accept:** double-click pay/reverse creates one record; simulated 5xx shows friendly message.

### Phase 9 — Bonus: branch due report + load test
- Due report endpoint/UI; load test script + README results.
- **Accept:** due report totals reconcile with student dues; load test report includes error rate.

### Phase 10 — Docs + submission
- Finalize README, DECISIONS.md, AI_USAGE.md; verify setup from scratch; tag/release optional.
- **Accept:** a fresh clone runs by following README only.

---

## 13. Test Cases (acceptance checklist)

**Financials**
- [ ] Discount 87.5 rounds to 88.
- [ ] Discount 0 → payable = total fee.
- [ ] Discount 100 → payable = 0, due = 0.
- [ ] Discount with >2 decimals rejected (400).
- [ ] Discount outside 0–100 rejected (400).

**Fee snapshot**
- [ ] Enroll → change course fee → student's payable/due unchanged.

**Payments**
- [ ] Pay exactly due → due becomes 0.
- [ ] Pay more than due → 422, no payment recorded.
- [ ] Two concurrent pays summing > due → only valid amount(s) accepted, never over-due.
- [ ] Double-submit same payment → only one payment created (idempotency).
- [ ] Receipt numbers: 10 digits, branch-identifying, sequential, no dup, no skip, stable across concurrency.
- [ ] Failed payment does not consume a receipt number.

**Reversals**
- [ ] Reverse with reason restores due.
- [ ] Re-reverse same payment → 409.
- [ ] Double-submit reversal → only one reversal.
- [ ] Concurrent pay + reverse on same student serialized correctly.
- [ ] Original payment record still present and unchanged after reversal.

**Reports**
- [ ] Payment on day D appears in branch report for D.
- [ ] Reversal on day D+1 appears on D+1, not D.
- [ ] Past-day report unchanged after later reversal.
- [ ] Branch of reversal = original payment's branch in report.
- [ ] Future `receivedAt` rejected.
- [ ] Report boundaries use Asia/Dhaka, not server TZ (verify with server in UTC).

**UI**
- [ ] Branch dropdown drives all payment branching.
- [ ] All times display in Asia/Dhaka regardless of browser TZ.
- [ ] Errors always visible (banner/toast), never blank page/console-only.
- [ ] Buttons disabled in flight.

---

## 14. Open Decisions to Record in DECISIONS.md
When implementing, decide and document:
- Fee history model (fee history table vs. current fee + snapshot) — snapshot on enrollment is mandatory either way.
- Redis purpose (which reads are cached, TTL, invalidation) and fallback if Redis is down.
- Receipt number format: how 10 digits encode branch + sequence (e.g. `BB` branch + 8-digit per-branch sequence) and how gap-free is guaranteed (e.g. per-branch counter row locked in same tx as payment, or Postgres sequence with retry — must not skip on rollback).
- Idempotency mechanism (client request key + Redis/DB unique constraint).
- Concurrency mechanism (row locks vs advisory locks vs serializable).
- Timezone source (Npgsql `timestamptz` + convert to Asia/Dhaka, or store UTC and convert in app).
- Error envelope shape and status-code mapping.
- What must change before production (auth, secrets management, observability, backups, etc.).

---

## 15. Definition of Done
- All mandatory rules in section 7 satisfied and demonstrably tested.
- All 11 API endpoints implemented and reachable from the UI.
- All 6 UI screens functional.
- Concurrency + receipt-gap + reversal-once + timezone behaviors verified.
- README lets a fresh reviewer run everything.
- DECISIONS.md and AI_USAGE.md complete.
- Meaningful git history (multiple commits, no single dump).
