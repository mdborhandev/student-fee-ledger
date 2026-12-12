import { useEffect, useState } from "react";
import { Link } from "react-router-dom";
import { api } from "../api/client";
import type { StudentListItem } from "../api/types";
import { Alert, EmptyState, PageHeader, Spinner } from "../components/ui";
import { formatTaka } from "../lib/format";

export function StudentsPage() {
  const [search, setSearch] = useState("");
  const [students, setStudents] = useState<StudentListItem[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    let cancelled = false;
    const handle = setTimeout(async () => {
      setLoading(true);
      setError(null);
      try {
        const list = await api.getStudents(search);
        if (!cancelled) setStudents(list);
      } catch (err) {
        if (!cancelled) setError(err instanceof Error ? err.message : "Failed to load students.");
      } finally {
        if (!cancelled) setLoading(false);
      }
    }, 250);

    return () => {
      cancelled = true;
      clearTimeout(handle);
    };
  }, [search]);

  return (
    <div className="stack">
      <PageHeader
        title="Students"
        subtitle="Search enrolled students and see payable, collected and due at a glance."
        actions={
          <input
            className="search-input"
            value={search}
            onChange={(e) => setSearch(e.target.value)}
            placeholder="Search by name or mobile…"
            aria-label="Search students"
          />
        }
      />

      {error && <Alert tone="error">{error}</Alert>}

      <section className="card">
        {loading ? (
          <Spinner label="Loading students" />
        ) : students.length === 0 ? (
          <EmptyState
            title={search ? "No matching students" : "No students enrolled yet"}
            hint={search ? "Try a different name or mobile number." : "Use the Enroll page to add your first student."}
          />
        ) : (
          <table className="table">
            <thead>
              <tr>
                <th>Student</th>
                <th>Mobile</th>
                <th>Program</th>
                <th className="num">Payable</th>
                <th className="num">Collected</th>
                <th className="num">Due</th>
              </tr>
            </thead>
            <tbody>
              {students.map((s) => (
                <tr key={s.id}>
                  <td>
                    <Link to={`/students/${s.id}`} className="row-link">
                      {s.name}
                    </Link>
                    <div className="muted small">{s.branchName}</div>
                  </td>
                  <td className="mono">{s.mobile}</td>
                  <td>{s.programName}</td>
                  <td className="num mono">{formatTaka(s.totalPayable)}</td>
                  <td className="num mono">{formatTaka(s.totalCollected)}</td>
                  <td className={`num mono ${s.currentDue > 0 ? "due" : "settled"}`}>
                    {formatTaka(s.currentDue)}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </section>
    </div>
  );
}
