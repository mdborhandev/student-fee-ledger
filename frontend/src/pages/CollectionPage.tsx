import { useCallback, useEffect, useState } from "react";
import { api } from "../api/client";
import type { CollectionReport } from "../api/types";
import { Alert, EmptyState, PageHeader, Spinner } from "../components/ui";
import { useBranch } from "../context/BranchContext";
import { formatDateTime, formatTaka, todayDhaka } from "../lib/format";

export function CollectionPage() {
  const { branches, selectedBranchId, setSelectedBranchId } = useBranch();
  const [date, setDate] = useState(todayDhaka());
  const [report, setReport] = useState<CollectionReport | null>(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const load = useCallback(async () => {
    if (!selectedBranchId || !date) {
      setReport(null);
      return;
    }
    setLoading(true);
    setError(null);
    try {
      setReport(await api.getCollections(selectedBranchId, date));
    } catch (err) {
      setError(err instanceof Error ? err.message : "Failed to load the collection report.");
      setReport(null);
    } finally {
      setLoading(false);
    }
  }, [selectedBranchId, date]);

  useEffect(() => {
    void load();
  }, [load]);

  return (
    <div className="stack">
      <PageHeader
        title="Daily collection"
        subtitle="Payments and reversals for a branch on a Dhaka calendar day. Use this to reconcile cash."
      />

      <section className="card">
        <div className="filter-bar">
          <label className="field inline">
            <span>Branch</span>
            <select value={selectedBranchId} onChange={(e) => setSelectedBranchId(e.target.value)}>
              {branches.length === 0 && <option value="">No branches</option>}
              {branches.map((b) => (
                <option key={b.id} value={b.id}>
                  {b.code} · {b.name}
                </option>
              ))}
            </select>
          </label>
          <label className="field inline">
            <span>Date (Dhaka)</span>
            <input type="date" value={date} onChange={(e) => setDate(e.target.value)} />
          </label>
          <button className="btn btn-secondary" onClick={() => void load()} disabled={loading}>
            Refresh
          </button>
        </div>
      </section>

      {error && <Alert tone="error">{error}</Alert>}

      {loading ? (
        <Spinner label="Loading report" />
      ) : !selectedBranchId ? (
        <EmptyState title="Select a branch" hint="Choose a branch at the top to view its collection." />
      ) : report ? (
        <>
          <div className="stats">
            <Stat label="Payments" value={formatTaka(report.totalPayments)} tone="success" />
            <Stat label="Reversals" value={formatTaka(report.totalReversals)} tone="due" />
            <Stat label="Net collection" value={formatTaka(report.netCollection)} />
          </div>

          <section className="card">
            <div className="card-head">
              <h2 className="card-title">
                {report.branchName} · {report.date}
              </h2>
              <span className="muted small">{report.lines.length} transaction(s)</span>
            </div>
            {report.lines.length === 0 ? (
              <EmptyState title="No transactions on this day" />
            ) : (
              <table className="table">
                <thead>
                  <tr>
                    <th>Time (Dhaka)</th>
                    <th>Type</th>
                    <th>Receipt</th>
                    <th>Student</th>
                    <th>Note</th>
                    <th className="num">Amount</th>
                  </tr>
                </thead>
                <tbody>
                  {report.lines.map((line, index) => (
                    <tr key={`${line.paymentId}-${line.type}-${index}`}>
                      <td>{formatDateTime(line.timestampUtc)}</td>
                      <td>
                        <span className={`pill ${line.type === "PAYMENT" ? "pill-success" : "pill-danger"}`}>
                          {line.type}
                        </span>
                      </td>
                      <td className="mono">{line.receiptNumber}</td>
                      <td>{line.studentName}</td>
                      <td className="muted small">{line.reversalReason ?? "—"}</td>
                      <td className={`num mono ${line.signedAmount < 0 ? "due" : "settled"}`}>
                        {line.signedAmount < 0 ? "−" : "+"}
                        {formatTaka(Math.abs(line.signedAmount))}
                      </td>
                    </tr>
                  ))}
                </tbody>
                <tfoot>
                  <tr>
                    <td colSpan={5}>Net collection</td>
                    <td className="num mono strong">{formatTaka(report.netCollection)}</td>
                  </tr>
                </tfoot>
              </table>
            )}
          </section>
        </>
      ) : null}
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
