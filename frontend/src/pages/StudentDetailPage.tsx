import { useCallback, useEffect, useRef, useState } from "react";
import { Link, useParams } from "react-router-dom";
import { api } from "../api/client";
import type { Payment, StudentDetail } from "../api/types";
import { Alert, EmptyState, Modal, PageHeader, Spinner, StatusBadge } from "../components/ui";
import { useBranch } from "../context/BranchContext";
import { dhakaInputToUtcIso, formatDateTime, formatPercent, formatTaka, newIdempotencyKey } from "../lib/format";

export function StudentDetailPage() {
  const { studentId = "" } = useParams();
  const { selectedBranchId, branches } = useBranch();

  const [student, setStudent] = useState<StudentDetail | null>(null);
  const [loading, setLoading] = useState(true);
  const [loadError, setLoadError] = useState<string | null>(null);

  const [amount, setAmount] = useState("");
  const [receivedAtLocal, setReceivedAtLocal] = useState("");
  const [submitting, setSubmitting] = useState(false);
  const [paymentError, setPaymentError] = useState<string | null>(null);
  const [receipt, setReceipt] = useState<Payment | null>(null);
  const paymentKeyRef = useRef<string>(newIdempotencyKey());

  const [reversingPayment, setReversingPayment] = useState<Payment | null>(null);
  const [reason, setReason] = useState("");
  const [reversing, setReversing] = useState(false);
  const [reversalError, setReversalError] = useState<string | null>(null);
  const reversalKeyRef = useRef<string>("");

  const load = useCallback(async () => {
    setLoadError(null);
    try {
      setStudent(await api.getStudent(studentId));
    } catch (err) {
      setLoadError(err instanceof Error ? err.message : "Failed to load student.");
    } finally {
      setLoading(false);
    }
  }, [studentId]);

  useEffect(() => {
    setLoading(true);
    void load();
  }, [load]);

  const onSubmitPayment = async (e: React.FormEvent) => {
    e.preventDefault();
    setPaymentError(null);
    setReceipt(null);

    if (!student) return;
    if (!selectedBranchId) {
      setPaymentError("Select a branch at the top of the page before receiving payment.");
      return;
    }
    const value = Number(amount);
    if (!Number.isInteger(value) || value <= 0) {
      setPaymentError("Enter a whole-Taka amount greater than zero.");
      return;
    }
    if (value > student.currentDue) {
      setPaymentError(`Amount exceeds the current due of ${formatTaka(student.currentDue)}.`);
      return;
    }

    setSubmitting(true);
    try {
      const paid = await api.receivePayment(student.id, {
        amount: value,
        branchId: selectedBranchId,
        receivedAt: receivedAtLocal ? dhakaInputToUtcIso(receivedAtLocal) : undefined,
        idempotencyKey: paymentKeyRef.current,
      });
      paymentKeyRef.current = newIdempotencyKey();
      setReceipt(paid);
      setAmount("");
      setReceivedAtLocal("");
      await load();
    } catch (err) {
      setPaymentError(err instanceof Error ? err.message : "Payment failed.");
    } finally {
      setSubmitting(false);
    }
  };

  const openReversal = (payment: Payment) => {
    setReversingPayment(payment);
    setReason("");
    setReversalError(null);
    reversalKeyRef.current = newIdempotencyKey();
  };

  const onSubmitReversal = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!reversingPayment) return;
    setReversalError(null);
    if (!reason.trim()) {
      setReversalError("A reversal reason is required.");
      return;
    }

    setReversing(true);
    try {
      await api.reversePayment(reversingPayment.id, {
        reason: reason.trim(),
        reversedBranchId: selectedBranchId || undefined,
        idempotencyKey: reversalKeyRef.current,
      });
      setReversingPayment(null);
      setReason("");
      await load();
    } catch (err) {
      setReversalError(err instanceof Error ? err.message : "Reversal failed.");
    } finally {
      setReversing(false);
    }
  };

  if (loading) {
    return (
      <div className="stack">
        <Spinner label="Loading student" />
      </div>
    );
  }

  if (loadError) {
    return (
      <div className="stack">
        <Alert tone="error">{loadError}</Alert>
        <Link to="/students" className="btn btn-secondary">
          Back to students
        </Link>
      </div>
    );
  }

  if (!student) {
    return <EmptyState title="Student not found" />;
  }

  const branchName = branches.find((b) => b.id === selectedBranchId)?.name ?? "No branch selected";

  return (
    <div className="stack">
      <div>
        <Link to="/students" className="back-link">
          ← Back to students
        </Link>
      </div>

      <PageHeader
        title={student.name}
        subtitle={`${student.mobile} · ${student.programName} · Enrolled at ${student.branchName} · Discount ${formatPercent(
          student.discountPercentage,
        )}`}
      />

      <div className="stats">
        <Stat label="Total payable" value={formatTaka(student.totalPayable)} />
        <Stat label="Total collected" value={formatTaka(student.totalCollected)} tone="success" />
        <Stat label="Current due" value={formatTaka(student.currentDue)} tone={student.currentDue > 0 ? "due" : "success"} />
      </div>

      <div className="grid-2 align-start">
        <section className="card">
          <h2 className="card-title">Enrollment &amp; fees</h2>
          <table className="table">
            <thead>
              <tr>
                <th>Course</th>
                <th className="num">Original fee</th>
                <th className="num">Discount</th>
                <th className="num">Payable</th>
              </tr>
            </thead>
            <tbody>
              {student.courses.map((c) => (
                <tr key={c.courseId}>
                  <td>{c.courseName}</td>
                  <td className="num mono">{formatTaka(c.originalFee)}</td>
                  <td className="num mono">−{formatTaka(c.discountAmount)}</td>
                  <td className="num mono strong">{formatTaka(c.payableAmount)}</td>
                </tr>
              ))}
            </tbody>
            <tfoot>
              <tr>
                <td>
                  Total <span className="muted">({formatPercent(student.discountPercentage)} off)</span>
                </td>
                <td className="num mono">{formatTaka(student.totalFee)}</td>
                <td className="num mono">−{formatTaka(student.totalDiscount)}</td>
                <td className="num mono strong">{formatTaka(student.totalPayable)}</td>
              </tr>
            </tfoot>
          </table>
        </section>

        <section className="card">
          <h2 className="card-title">Receive payment</h2>
          <p className="muted small">
            Receiving branch: <strong>{branchName}</strong>
          </p>
          <form className="form" onSubmit={onSubmitPayment}>
            {paymentError && (
              <Alert tone="error" onClose={() => setPaymentError(null)}>
                {paymentError}
              </Alert>
            )}
            {receipt && (
              <Alert tone="success" onClose={() => setReceipt(null)}>
                Payment received. Receipt <strong className="mono">{receipt.receiptNumber}</strong> for{" "}
                <strong>{formatTaka(receipt.amount)}</strong>.
              </Alert>
            )}
            <label className="field">
              <span>Amount (৳)</span>
              <input
                value={amount}
                onChange={(e) => setAmount(e.target.value.replace(/\D/g, ""))}
                placeholder={`Up to ${formatTaka(student.currentDue)}`}
                inputMode="numeric"
                disabled={student.currentDue <= 0}
              />
            </label>
            <label className="field">
              <span>Payment date &amp; time (optional)</span>
              <input
                type="datetime-local"
                value={receivedAtLocal}
                onChange={(e) => setReceivedAtLocal(e.target.value)}
                disabled={student.currentDue <= 0}
              />
              <span className="field-hint">Leave blank to use the current time. Interpreted in Asia/Dhaka.</span>
            </label>
            <button
              className="btn btn-primary"
              disabled={submitting || student.currentDue <= 0 || !selectedBranchId}
            >
              {submitting ? "Processing…" : student.currentDue <= 0 ? "Fully paid" : "Receive payment"}
            </button>
          </form>
        </section>
      </div>

      <section className="card">
        <h2 className="card-title">Payment history</h2>
        {student.payments.length === 0 ? (
          <EmptyState title="No payments yet" hint="Received payments will appear here with their receipts." />
        ) : (
          <table className="table">
            <thead>
              <tr>
                <th>Receipt</th>
                <th>Date (Dhaka)</th>
                <th>Branch</th>
                <th className="num">Amount</th>
                <th>Status</th>
                <th />
              </tr>
            </thead>
            <tbody>
              {student.payments.map((payment) => (
                <tr key={payment.id}>
                  <td className="mono">{payment.receiptNumber}</td>
                  <td>{formatDateTime(payment.receivedAtUtc)}</td>
                  <td>{payment.receivingBranchName}</td>
                  <td className="num mono">{formatTaka(payment.amount)}</td>
                  <td>
                    <StatusBadge status={payment.status} />
                    {payment.reversal && (
                      <div className="muted small">
                        {formatDateTime(payment.reversal.reversedAtUtc)} · {payment.reversal.reversedBranchName}
                        <br />
                        <em>{payment.reversal.reason}</em>
                      </div>
                    )}
                  </td>
                  <td className="num">
                    {payment.status === "COMPLETED" && (
                      <button className="btn btn-danger btn-sm" onClick={() => openReversal(payment)}>
                        Reverse
                      </button>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </section>

      {reversingPayment && (
        <Modal title={`Reverse receipt ${reversingPayment.receiptNumber}`} onClose={() => setReversingPayment(null)}>
          <form className="form" onSubmit={onSubmitReversal}>
            <p className="muted">
              Reversing {formatTaka(reversingPayment.amount)} will restore the student&apos;s due. The original
              payment stays on record and cannot be reversed again.
            </p>
            {reversalError && (
              <Alert tone="error" onClose={() => setReversalError(null)}>
                {reversalError}
              </Alert>
            )}
            <label className="field">
              <span>Reason</span>
              <textarea
                rows={3}
                value={reason}
                onChange={(e) => setReason(e.target.value)}
                placeholder="e.g. Payment received by mistake"
              />
            </label>
            <div className="modal-actions">
              <button type="button" className="btn btn-secondary" onClick={() => setReversingPayment(null)}>
                Cancel
              </button>
              <button className="btn btn-danger" disabled={reversing}>
                {reversing ? "Reversing…" : "Confirm reversal"}
              </button>
            </div>
          </form>
        </Modal>
      )}
    </div>
  );
}

function Stat({ label, value, tone }: { label: string; value: string; tone?: "success" | "due" }) {
  return (
    <div className={`stat-card ${tone ?? ""}`}>
      <span className="stat-label">{label}</span>
      <span className="stat-value">{value}</span>
    </div>
  );
}
