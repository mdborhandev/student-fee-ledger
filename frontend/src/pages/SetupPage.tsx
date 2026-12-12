import { useCallback, useEffect, useState } from "react";
import { api } from "../api/client";
import type { Program } from "../api/types";
import { Alert, EmptyState, PageHeader, Spinner } from "../components/ui";
import { useBranch } from "../context/BranchContext";
import { formatTaka } from "../lib/format";

type Message = { tone: "error" | "success"; text: string } | null;

interface CourseDraft {
  name: string;
  fee: string;
}

export function SetupPage() {
  const { branches, refreshBranches } = useBranch();

  const [branchName, setBranchName] = useState("");
  const [branchCode, setBranchCode] = useState("");
  const [savingBranch, setSavingBranch] = useState(false);
  const [branchMsg, setBranchMsg] = useState<Message>(null);

  const [programName, setProgramName] = useState("");
  const [courseDrafts, setCourseDrafts] = useState<CourseDraft[]>([{ name: "", fee: "" }]);
  const [savingProgram, setSavingProgram] = useState(false);
  const [programMsg, setProgramMsg] = useState<Message>(null);

  const [programs, setPrograms] = useState<Program[]>([]);
  const [loadingPrograms, setLoadingPrograms] = useState(true);
  const [programsError, setProgramsError] = useState<string | null>(null);
  const [feeDrafts, setFeeDrafts] = useState<Record<string, string>>({});
  const [updatingCourse, setUpdatingCourse] = useState<string | null>(null);
  const [feeMsg, setFeeMsg] = useState<Message>(null);

  const loadPrograms = useCallback(async () => {
    setProgramsError(null);
    try {
      const list = await api.getPrograms();
      setPrograms(list);
    } catch (err) {
      setProgramsError(err instanceof Error ? err.message : "Failed to load programs.");
    } finally {
      setLoadingPrograms(false);
    }
  }, []);

  useEffect(() => {
    void loadPrograms();
  }, [loadPrograms]);

  const onCreateBranch = async (e: React.FormEvent) => {
    e.preventDefault();
    setBranchMsg(null);
    if (!branchName.trim()) {
      setBranchMsg({ tone: "error", text: "Branch name is required." });
      return;
    }
    setSavingBranch(true);
    try {
      const created = await api.createBranch(branchName.trim(), branchCode.trim() || undefined);
      setBranchName("");
      setBranchCode("");
      setBranchMsg({ tone: "success", text: `Branch "${created.name}" created with code ${created.code}.` });
      await refreshBranches();
    } catch (err) {
      setBranchMsg({ tone: "error", text: err instanceof Error ? err.message : "Failed to create branch." });
    } finally {
      setSavingBranch(false);
    }
  };

  const updateCourseDraft = (index: number, patch: Partial<CourseDraft>) => {
    setCourseDrafts((drafts) => drafts.map((d, i) => (i === index ? { ...d, ...patch } : d)));
  };

  const addCourseDraft = () => setCourseDrafts((drafts) => [...drafts, { name: "", fee: "" }]);
  const removeCourseDraft = (index: number) =>
    setCourseDrafts((drafts) => (drafts.length === 1 ? drafts : drafts.filter((_, i) => i !== index)));

  const onCreateProgram = async (e: React.FormEvent) => {
    e.preventDefault();
    setProgramMsg(null);
    if (!programName.trim()) {
      setProgramMsg({ tone: "error", text: "Program name is required." });
      return;
    }
    const courses = courseDrafts.map((d) => ({ name: d.name.trim(), fee: Number(d.fee) }));
    if (courses.some((c) => !c.name)) {
      setProgramMsg({ tone: "error", text: "Every course needs a name." });
      return;
    }
    if (courses.some((c) => !Number.isInteger(c.fee) || c.fee < 0)) {
      setProgramMsg({ tone: "error", text: "Course fees must be whole Taka (0 or more)." });
      return;
    }
    setSavingProgram(true);
    try {
      const created = await api.createProgram(programName.trim(), courses);
      setProgramName("");
      setCourseDrafts([{ name: "", fee: "" }]);
      setProgramMsg({ tone: "success", text: `Program "${created.name}" created.` });
      await loadPrograms();
    } catch (err) {
      setProgramMsg({ tone: "error", text: err instanceof Error ? err.message : "Failed to create program." });
    } finally {
      setSavingProgram(false);
    }
  };

  const onUpdateFee = async (courseId: string) => {
    setFeeMsg(null);
    const raw = feeDrafts[courseId];
    const fee = Number(raw);
    if (!raw || !Number.isInteger(fee) || fee < 0) {
      setFeeMsg({ tone: "error", text: "Fee must be a whole number (0 or more)." });
      return;
    }
    setUpdatingCourse(courseId);
    try {
      await api.updateCourseFee(courseId, fee);
      setFeeMsg({ tone: "success", text: "Course fee updated. Existing students keep their original fee." });
      await loadPrograms();
    } catch (err) {
      setFeeMsg({ tone: "error", text: err instanceof Error ? err.message : "Failed to update fee." });
    } finally {
      setUpdatingCourse(null);
    }
  };

  return (
    <div className="stack">
      <PageHeader
        title="Setup"
        subtitle="Create branches and programs, and keep course fees up to date."
      />

      <div className="grid-2">
        <section className="card">
          <h2 className="card-title">Branches</h2>
          <form onSubmit={onCreateBranch} className="form">
            {branchMsg && (
              <Alert tone={branchMsg.tone} onClose={() => setBranchMsg(null)}>
                {branchMsg.text}
              </Alert>
            )}
            <label className="field">
              <span>Branch name</span>
              <input
                value={branchName}
                onChange={(e) => setBranchName(e.target.value)}
                placeholder="e.g. Dhaka Main"
              />
            </label>
            <label className="field">
              <span>Branch code (optional, 2 digits)</span>
              <input
                value={branchCode}
                onChange={(e) => setBranchCode(e.target.value.replace(/\D/g, "").slice(0, 2))}
                placeholder="Auto-assigned if blank"
                inputMode="numeric"
              />
            </label>
            <button className="btn btn-primary" disabled={savingBranch}>
              {savingBranch ? "Creating…" : "Create branch"}
            </button>
          </form>

          <table className="table compact">
            <thead>
              <tr>
                <th>Code</th>
                <th>Name</th>
              </tr>
            </thead>
            <tbody>
              {branches.length === 0 ? (
                <tr>
                  <td colSpan={2} className="muted">
                    No branches yet.
                  </td>
                </tr>
              ) : (
                branches.map((b) => (
                  <tr key={b.id}>
                    <td className="mono">{b.code}</td>
                    <td>{b.name}</td>
                  </tr>
                ))
              )}
            </tbody>
          </table>
        </section>

        <section className="card">
          <h2 className="card-title">Create program</h2>
          <form onSubmit={onCreateProgram} className="form">
            {programMsg && (
              <Alert tone={programMsg.tone} onClose={() => setProgramMsg(null)}>
                {programMsg.text}
              </Alert>
            )}
            <label className="field">
              <span>Program name</span>
              <input
                value={programName}
                onChange={(e) => setProgramName(e.target.value)}
                placeholder="e.g. Web Development - Spring 2027"
              />
            </label>

            <div className="field">
              <span>Courses</span>
              <div className="stack-sm">
                {courseDrafts.map((draft, index) => (
                  <div className="course-draft" key={index}>
                    <input
                      value={draft.name}
                      onChange={(e) => updateCourseDraft(index, { name: e.target.value })}
                      placeholder={`Course ${index + 1} name`}
                    />
                    <input
                      value={draft.fee}
                      onChange={(e) => updateCourseDraft(index, { fee: e.target.value.replace(/\D/g, "") })}
                      placeholder="Fee (৳)"
                      inputMode="numeric"
                      className="fee-input"
                    />
                    <button
                      type="button"
                      className="btn btn-ghost btn-sm"
                      onClick={() => removeCourseDraft(index)}
                      disabled={courseDrafts.length === 1}
                      aria-label="Remove course"
                    >
                      ×
                    </button>
                  </div>
                ))}
              </div>
              <button type="button" className="btn btn-ghost btn-sm self-start" onClick={addCourseDraft}>
                + Add course
              </button>
            </div>

            <button className="btn btn-primary" disabled={savingProgram}>
              {savingProgram ? "Creating…" : "Create program"}
            </button>
          </form>
        </section>
      </div>

      <section className="card">
        <div className="card-head">
          <h2 className="card-title">Programs &amp; current fees</h2>
          {feeMsg && (
            <Alert tone={feeMsg.tone} onClose={() => setFeeMsg(null)}>
              {feeMsg.text}
            </Alert>
          )}
        </div>

        {loadingPrograms ? (
          <Spinner label="Loading programs" />
        ) : programsError ? (
          <Alert tone="error">{programsError}</Alert>
        ) : programs.length === 0 ? (
          <EmptyState title="No programs yet" hint="Create a program above to get started." />
        ) : (
          <div className="stack">
            {programs.map((program) => (
              <div key={program.id} className="program-block">
                <h3 className="program-name">{program.name}</h3>
                <table className="table compact">
                  <thead>
                    <tr>
                      <th>Course</th>
                      <th>Current fee</th>
                      <th>Update fee</th>
                    </tr>
                  </thead>
                  <tbody>
                    {program.courses.map((course) => (
                      <tr key={course.id}>
                        <td>{course.name}</td>
                        <td className="mono">{formatTaka(course.currentFee)}</td>
                        <td>
                          <div className="inline-edit">
                            <input
                              inputMode="numeric"
                              value={feeDrafts[course.id] ?? String(course.currentFee)}
                              onChange={(e) =>
                                setFeeDrafts((prev) => ({
                                  ...prev,
                                  [course.id]: e.target.value.replace(/\D/g, ""),
                                }))
                              }
                              className="fee-input"
                            />
                            <button
                              className="btn btn-secondary btn-sm"
                              onClick={() => void onUpdateFee(course.id)}
                              disabled={updatingCourse === course.id}
                            >
                              {updatingCourse === course.id ? "Saving…" : "Update"}
                            </button>
                          </div>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            ))}
          </div>
        )}
      </section>
    </div>
  );
}
