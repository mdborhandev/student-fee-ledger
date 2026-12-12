import { Link, NavLink, Outlet } from "react-router-dom";
import { useBranch } from "../context/BranchContext";

const NAV = [
  { to: "/students", label: "Students" },
  { to: "/enroll", label: "Enroll" },
  { to: "/collections", label: "Daily Collection" },
  { to: "/dues", label: "Branch Dues" },
  { to: "/setup", label: "Setup" },
];

export function Layout() {
  const { branches, selectedBranchId, setSelectedBranchId, loading, error } = useBranch();

  return (
    <div className="app-shell">
      <header className="topbar">
        <Link to="/students" className="brand" aria-label="FeeLedger home">
          <span className="brand-mark">৳</span>
          <span className="brand-text">
            Fee<span>Ledger</span>
          </span>
        </Link>

        <nav className="nav">
          {NAV.map((item) => (
            <NavLink
              key={item.to}
              to={item.to}
              className={({ isActive }) => `nav-link${isActive ? " active" : ""}`}
            >
              {item.label}
            </NavLink>
          ))}
        </nav>

        <div className="branch-picker">
          <label htmlFor="branch-select">Branch</label>
          <select
            id="branch-select"
            value={selectedBranchId}
            onChange={(e) => setSelectedBranchId(e.target.value)}
            disabled={loading || branches.length === 0}
          >
            {branches.length === 0 && <option value="">No branches</option>}
            {branches.map((b) => (
              <option key={b.id} value={b.id}>
                {b.code} · {b.name}
              </option>
            ))}
          </select>
        </div>
      </header>

      {error && <div className="global-error">{error}</div>}

      {branches.length === 0 && !loading && !error && (
        <div className="global-notice">
          No branches exist yet. <Link to="/setup">Create your first branch</Link> to get started.
        </div>
      )}

      <main className="content">
        <Outlet />
      </main>

      <footer className="footer">
        Student Fee &amp; Due Ledger · Times shown in Asia/Dhaka (UTC+6)
      </footer>
    </div>
  );
}
