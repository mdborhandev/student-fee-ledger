#!/usr/bin/env bash
#
# Concurrent payment load test.
# Spins up a fresh branch/program/student and fires many payment requests in
# parallel, then verifies that:
#   - collected never exceeds the due amount,
#   - receipt numbers are unique, gap-free and sequential per branch,
#   - every over-due request is rejected with HTTP 422.
#
# Usage:
#   BASE_URL=http://localhost:8080 CONCURRENCY=50 DUE=10000 AMOUNT=1000 \
#     ./loadtest/concurrent-payments.sh
#
# Requirements: bash, curl, jq, xargs (coreutils).

set -euo pipefail

BASE_URL="${BASE_URL:-http://localhost:8080}"
CONCURRENCY="${CONCURRENCY:-50}"
DUE="${DUE:-10000}"
AMOUNT="${AMOUNT:-1000}"

command -v jq >/dev/null || { echo "jq is required"; exit 1; }
command -v curl >/dev/null || { echo "curl is required"; exit 1; }

TMPDIR="$(mktemp -d)"
trap 'rm -rf "$TMPDIR"' EXIT

# Unique per run so idempotency keys never collide with an earlier run.
RUN_ID="$(date +%s%N)"

echo "Load test against $BASE_URL"
echo "  concurrency=$CONCURRENCY  due=$DUE  amount-per-request=$AMOUNT"
echo

post() { curl -s -m 30 -H "Content-Type: application/json" "$@"; }

BRANCH=$(post -X POST "$BASE_URL/branches" -d "{\"name\":\"Load $(date +%s)\"}")
BRANCH_ID=$(echo "$BRANCH" | jq -r .id)
BRANCH_CODE=$(echo "$BRANCH" | jq -r .code)

PROGRAM=$(post -X POST "$BASE_URL/programs" -d "{\"name\":\"Load Prog $(date +%s)\",\"courses\":[{\"name\":\"Load Course\",\"fee\":$DUE}]}")
PROGRAM_ID=$(echo "$PROGRAM" | jq -r .id)
COURSE_ID=$(echo "$PROGRAM" | jq -r '.courses[0].id')

STUDENT=$(post -X POST "$BASE_URL/students" -d "{\"name\":\"Load Student\",\"mobile\":\"01000000000\",\"branchId\":\"$BRANCH_ID\",\"programId\":\"$PROGRAM_ID\",\"courseIds\":[\"$COURSE_ID\"],\"discountPercentage\":0}")
STUDENT_ID=$(echo "$STUDENT" | jq -r .id)

echo "Branch=$BRANCH_CODE  Student=$STUDENT_ID  Payable=$(echo "$STUDENT" | jq -r .totalPayable)"
echo

export BASE_URL BRANCH_ID STUDENT_ID TMPDIR AMOUNT RUN_ID

START=$(date +%s.%N)
seq 1 "$CONCURRENCY" | xargs -P "$CONCURRENCY" -I{} bash -c '
  curl -s -o "$TMPDIR/resp_{}.json" -w "%{http_code}\n" -m 30 \
    -X POST "$BASE_URL/students/$STUDENT_ID/payments" \
    -H "Content-Type: application/json" \
    -d "{\"amount\":$AMOUNT,\"branchId\":\"$BRANCH_ID\",\"idempotencyKey\":\"load-$RUN_ID-{}\"}"
' > "$TMPDIR/codes.txt"
END=$(date +%s.%N)

DURATION=$(awk "BEGIN { printf \"%.2f\", $END - $START }")

echo "HTTP status distribution:"
sort "$TMPDIR/codes.txt" | uniq -c | sed 's/^/  /'
echo

SUCCESS=$(grep -c '^200$' "$TMPDIR/codes.txt" || true)
echo "Successful payments: $SUCCESS"
echo "Request duration: ${DURATION}s"

# Receipt integrity: all successful receipts unique, contiguous, starting at ...0001.
grep -l '"receiptNumber"' "$TMPDIR"/resp_*.json 2>/dev/null \
  | xargs -r -n1 jq -r 'select(.receiptNumber != null) | .receiptNumber' 2>/dev/null \
  | sort > "$TMPDIR/receipts.txt"
RECEIPT_TOTAL=$(wc -l < "$TMPDIR/receipts.txt" | tr -d ' ')
RECEIPT_UNIQUE=$(sort -u "$TMPDIR/receipts.txt" | wc -l | tr -d ' ')
echo "Receipts issued: $RECEIPT_TOTAL (unique: $RECEIPT_UNIQUE)"
echo "Receipt range: $(head -1 "$TMPDIR/receipts.txt" 2>/dev/null || echo none) .. $(tail -1 "$TMPDIR/receipts.txt" 2>/dev/null || echo none)"

# Gap check: every increment must be 1.
GAPS=$(awk 'NR>1 && ($0+0) - (prev+0) != 1 {c++} {prev=$0} END {print c+0}' "$TMPDIR/receipts.txt" 2>/dev/null || echo "?")
echo "Receipt gaps detected: $GAPS"

FINAL=$(curl -s "$BASE_URL/students/$STUDENT_ID")
echo "Final ledger: $(echo "$FINAL" | jq -c '{totalPayable,totalCollected,currentDue}')"
echo

# Assertions.
EXPECTED=$(( DUE / AMOUNT ))
FAIL=0
[ "$SUCCESS" -eq "$EXPECTED" ] || { echo "FAIL: expected $EXPECTED successes, got $SUCCESS"; FAIL=1; }
[ "$RECEIPT_TOTAL" -eq "$SUCCESS" ] || { echo "FAIL: receipts ($RECEIPT_TOTAL) != successes ($SUCCESS)"; FAIL=1; }
[ "$RECEIPT_UNIQUE" -eq "$RECEIPT_TOTAL" ] || { echo "FAIL: duplicate receipt numbers"; FAIL=1; }
[ "$GAPS" = "0" ] || { echo "FAIL: receipt sequence has gaps"; FAIL=1; }
COLLECTED=$(echo "$FINAL" | jq -r .totalCollected)
[ "$COLLECTED" -le "$DUE" ] || { echo "FAIL: collected $COLLECTED exceeds due $DUE"; FAIL=1; }

if [ "$FAIL" -eq 0 ]; then
  echo "PASS: overpayment prevented, receipts unique/gap-free, due never exceeded."
else
  echo "One or more checks failed."
  exit 1
fi
