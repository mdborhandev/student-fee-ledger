# Frontend (React + TypeScript + Vite)

The Student Fee & Due Ledger frontend. See the repository root
[`README.md`](../README.md) for full setup, backend prerequisites and usage.

## Quick start

```bash
npm install
npm run dev      # http://localhost:5173
npm run build    # type-check + production build
```

## Configuration

| Variable | Default | Purpose |
|----------|---------|---------|
| `VITE_API_URL` | `http://localhost:8080` | Backend base URL used by the browser |

Copy `.env.example` to `.env` to override. The backend must allow the frontend origin via
`Frontend__ApiCorsOrigin` (defaults to `http://localhost:5173`).

## Structure

```text
src/
├── api/          # typed API client + response types
├── components/   # layout, shared UI, error boundary
├── context/      # global branch selection (persisted)
├── lib/          # Dhaka time formatting, idempotency keys, fee preview math
└── pages/        # Setup, Enrollment, Students, StudentDetail, Collection, Dues
```
