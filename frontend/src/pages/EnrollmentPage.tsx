import { useCallback, useEffect, useMemo, useState } from "react";
import { Link } from "react-router-dom";
import { api } from "../api/client";
import type { Program, StudentDetail } from "../api/types";
import { Alert, PageHeader, Spinner } from "../components/ui";
import { useBranch } from "../context/BranchContext";
import { previewAllocation } from "../lib/finance";
import { formatPercent, formatTaka } from "../lib/format";

export function EnrollmentPage() {
  const { branches, selectedBranchId, setSelectedBranchId } = useBranch();

  const [name, setName] = useState("");
  const [mobile, setMobile] = useState("");
  const [programId, setProgramId] = useState("");
  const [selectedCourseIds, setSelectedCourseIds] = useState<string[]>([]);
  const [discount, setDiscount] = useState("0");

  const [programs, setPrograms] = useState<Program[]>([]);
  const [loadingPrograms, setLoadingPrograms] = useState(true);
  const [loadError, setLoadError] = useState<string | null>(null);

  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [result, setResult] = useState<StudentDetail | null>(null);

  const loadPrograms = useCallback(async () => {
    setLoadingPrograms(true);
    setLoadError(null);
    try {
      setPrograms(await api.getPrograms());
    } catch (err) {
      setLoadError(err instanceof Error ? err.message : "Failed to load programs.");
    } finally {
      setLoadingPrograms(false);
    }
  }, []);

  useEffect(() => {
    void loadPrograms();
  }, [loadPrograms]);

  const selectedProgram = programs.find((p) => p.id === programId) ?? null;

  const selectedCourses = useMemo(
    () => (selectedProgram ? selectedProgram.courses.filter((c) => selectedCourseIds.includes(c.id)) : []),
    [selectedProgram, selectedCourseIds],
  );

  const discountNumber = Number(discount);
  const discountValid =
    discount.trim() !== "" &&
    !Number.isNaN(discountNumber) &&
    discountNumber >= 0 &&
    discountNumber <= 100 &&
    /^\d{1,3}(\.\d{1,2})?$/.test(discount.trim());

  const preview = useMemo(
    () =>
      previewAllocation(
        selectedCourses.map((c) => ({ courseId: c.id, courseName: c.name, fee: c.currentFee })),
        discountValid ? discountNumber : 0,
      ),
    [selectedCourses, discountNumber, discountValid],
  );

  const onProgramChange = (id: string) => {
    setProgramId(id);
    setSelectedCourseIds([]);
    setResult(null);
  };

  const toggleCourse = (id: string) => {
    setSelectedCourseIds((ids) => (ids.includes(id) ? ids.filter((x) => x !== id) : [...ids, id]));
    setResult(null);
  };

  const onSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setResult(null);

    if (!selectedBranchId) {
      setError("Select a branch at the top of the page first.");
      return;
    }
    if (!name.trim()) {
      setError("Student name is required.");
      return;
    }
    if (!mobile.trim()) {
      setError("Mobile number is required.");
      return;
    }
    if (!programId) {
      setError("Select a program.");
      return;
    }
    if (selectedCourseIds.length === 0) {
      setError("Select at least one course.");
      return;
    }
    if (!discountValid) {
      setError("Discount must be between 0 and 100 with at most two decimals.");
      return;
    }

    setSubmitting(true);
    try {
      const student = await api.enrollStudent({
        name: name.trim(),
        mobile: mobile.trim(),
        branchId: selectedBranchId,
        programId,
        courseIds: selectedCourseIds,
        discountPercentage: discountNumber,
      });
      setResult(student);
      setName("");
      setMobile("");
      setSelectedCourseIds([]);
    } catch (err) {
      setError(err instanceof Error ? err.message : "Enrollment failed.");
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div className="stack">
      <PageHeader
        title="Enroll student"
        subtitle="Fees are snapshotted at enrollment time. Later fee changes never affect this student."
      />

      {error && (
        <Alert tone="error" onClose={() => setError(null)}>
          {error}
        </Alert>
      )}

      {result && (
        <div className="card result-card">
          <div className="result-head">
            <div>
              <h2 className="card-title">Enrollment saved</h2>
              <p className="muted">
                {result.name} · {result.mobile} · {result.branchName}
              </p>
            </div>
            <Link to={`/students/${result.id}`} className="btn btn-primary">
              View student ledger
            </Link>
          </div>
          <AllocationTable
            rows={result.courses}
            totalFee={result.totalFee}
            totalDiscount={result.totalDiscount}
            totalPayable={result.totalPayable}
            discountPercentage={result.discountPercentage}
          />
        </div>
      )}

      <div className="grid-2 align-start">
        <section className="card">
          <h2 className="card-title">Student details</h2>
          {loadingPrograms ? (
            <Spinner label="Loading programs" />
          ) : loadError ? (
            <Alert tone="error">{loadError}</Alert>
          ) : (
            <form className="form" onSubmit={onSubmit}>
              <label className="field">
                <span>Student name</span>
                <input value={name} onChange={(e) => setName(e.target.value)} placeholder="Full name" />
              </label>
              <label className="field">
                <span>Mobile number</span>
                <input
                  value={mobile}
                  onChange={(e) => setMobile(e.target.value)}
                  placeholder="01XXXXXXXXX"
                  inputMode="tel"
                />
              </label>
              <label className="field">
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
              <label className="field">
                <span>Program</span>
                <select value={programId} onChange={(e) => onProgramChange(e.target.value)}>
                  <option value="">Select a program</option>
                  {programs.map((p) => (
                    <option key={p.id} value={p.id}>
                      {p.name}
                    </option>
                  ))}
                </select>
              </label>

              {selectedProgram && (
                <div className="field">
                  <span>Courses</span>
                  <div className="checkbox-list">
                    {selectedProgram.courses.map((course) => (
                      <label key={course.id} className="checkbox-row">
                        <input
                          type="checkbox"
                          checked={selectedCourseIds.includes(course.id)}
                          onChange={() => toggleCourse(course.id)}
                        />
                        <span className="checkbox-label">{course.name}</span>
                        <span className="mono muted">{formatTaka(course.currentFee)}</span>
                      </label>
                    ))}
                  </div>
                </div>
              )}

              <label className="field">
                <span>Discount percentage</span>
                <div className="input-suffix">
                  <input
                    value={discount}
                    onChange={(e) => setDiscount(e.target.value.replace(/[^\d.]/g, ""))}
                    placeholder="0"
                    inputMode="decimal"
                  />
                  <span>%</span>
                </div>
                {!discountValid && discount.trim() !== "" && (
                  <span className="field-error">Enter 0–100 with up to two decimals.</span>
                )}
              </label>

              <button className="btn btn-primary btn-lg" disabled={submitting}>
                {submitting ? "Saving…" : "Save enrollment"}
              </button>
            </form>
          )}
        </section>

        <section className="card preview-card">
          <h2 className="card-title">Fee preview</h2>
          {selectedCourses.length === 0 ? (
            <p className="muted">Select courses to see the fee breakdown.</p>
          ) : (
            <AllocationTable
              rows={preview.courses}
              totalFee={preview.totalFee}
              totalDiscount={preview.totalDiscount}
              totalPayable={preview.totalPayable}
              discountPercentage={discountValid ? discountNumber : 0}
            />
          )}
        </section>
      </div>
    </div>
  );
}

function AllocationTable({
  rows,
  totalFee,
  totalDiscount,
  totalPayable,
  discountPercentage,
}: {
  rows: {
    courseId: string;
    courseName: string;
    originalFee: number;
    discountAmount: number;
    payableAmount: number;
  }[];
  totalFee: number;
  totalDiscount: number;
  totalPayable: number;
  discountPercentage: number;
}) {
  return (
    <div className="allocation">
      <table className="table">
        <thead>
          <tr>
            <th>Course</th>
            <th className="num">Fee</th>
            <th className="num">Discount</th>
            <th className="num">Payable</th>
          </tr>
        </thead>
        <tbody>
          {rows.map((row) => (
            <tr key={row.courseId}>
              <td>{row.courseName}</td>
              <td className="num mono">{formatTaka(row.originalFee)}</td>
              <td className="num mono">−{formatTaka(row.discountAmount)}</td>
              <td className="num mono strong">{formatTaka(row.payableAmount)}</td>
            </tr>
          ))}
        </tbody>
        <tfoot>
          <tr>
            <td>
              Total <span className="muted">({formatPercent(discountPercentage)} discount)</span>
            </td>
            <td className="num mono">{formatTaka(totalFee)}</td>
            <td className="num mono">−{formatTaka(totalDiscount)}</td>
            <td className="num mono strong">{formatTaka(totalPayable)}</td>
          </tr>
        </tfoot>
      </table>
    </div>
  );
}
