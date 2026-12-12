import { useCallback, useEffect, useState } from "react";
import { api } from "../api/client";
import type { BranchDueReport } from "../api/types";
import { Alert, EmptyState, PageHeader, Spinner } from "../components/ui";
import { useBranch } from "../context/BranchContext";
import { formatTaka } from "../lib/format";

export function DuesPage() {
  const { branches, selectedBranchId, setSelectedBranchId } = useBranch();
  const [report, setReport] = useState<BranchDueReport | null>(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const load = useCallback(async () => {
    if (!selectedBranchId) {
      setReport(null);
      return;
    }
    setLoading(true);
    setError(null);
    try {
      setReport(await api.getBranchDues(selectedBranchId));
    } catch (err) {
      setError(err instanceof Error ? err.message : "Failed to load the due report.");
      setReport(null);
    } finally {
      setLoading(false);
    }
  }, [selectedBranchId]);

  useEffect(() => {
    void load();
  }, [load]);

  return (
    <div className="stack">
      <PageHeader
        title="Branch dues"
        subtitle="Outstanding dues across every student at a branch, grouped by program."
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
          <button className="btn btn-secondary" onClick={() => void load()} disabled={loading}>
            Refresh
          </button>
        </div>
      </section>

      {error && <Alert tone="error">{error}</Alert>}

      {loading ? (
        <Spinner label="Loading dues" />
      ) : !selectedBranchId ? (
        <EmptyState title="Select a branch" />
      ) : report ? (
        <>
          <div className="stats">
            <Stat label="Total due" value={formatTaka(report.totalDue)} tone={report.totalDue > 0 ? "due" : "success"} />
            <Stat label="Total payable" value={formatTaka(report.totalPayable)} />
            <Stat label="Total collected" value={formatTaka(report.totalCollected)} tone="success" />
            <Stat label="Students" value={String(report.studentCount)} />
          </div>

          <section className="card">
            <h2 className="card-title">{report.branchName} · due by program</h2>
            {report.programs.length === 0 ? (
              <EmptyState title="No students at this branch yet" />
            ) : (
              <table className="table">
                <thead>
                  <tr>
                    <th>Program</th>
                    <th className="num">Students</th>
                    <th className="num">Payable</th>
                    <th className="num">Collected</th>
                    <th className="num">Due</th>
                  </tr>
                </thead>
                <tbody>
                  {report.programs.map((p) => (
                    <tr key={p.programName}>
                      <td>{p.programName}</td>
                      <td className="num mono">{p.studentCount}</td>
                      <td className="num mono">{formatTaka(p.totalPayable)}</td>
                      <td className="num mono">{formatTaka(p.totalCollected)}</td>
                      <td className={`num mono ${p.totalDue > 0 ? "due" : "settled"}`}>
                        {formatTaka(p.totalDue)}
                      </td>
                    </tr>
                  ))}
                </tbody>
                <tfoot>
                  <tr>
                    <td>Total</td>
                    <td className="num mono">{report.studentCount}</td>
                    <td className="num mono">{formatTaka(report.totalPayable)}</td>
                    <td className="num mono">{formatTaka(report.totalCollected)}</td>
                    <td className="num mono strong">{formatTaka(report.totalDue)}</td>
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
