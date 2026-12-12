import { Navigate, Route, Routes } from "react-router-dom";
import { Layout } from "./components/Layout";
import { CollectionPage } from "./pages/CollectionPage";
import { DuesPage } from "./pages/DuesPage";
import { EnrollmentPage } from "./pages/EnrollmentPage";
import { SetupPage } from "./pages/SetupPage";
import { StudentDetailPage } from "./pages/StudentDetailPage";
import { StudentsPage } from "./pages/StudentsPage";

export default function App() {
  return (
    <Routes>
      <Route element={<Layout />}>
        <Route index element={<Navigate to="/students" replace />} />
        <Route path="students" element={<StudentsPage />} />
        <Route path="students/:studentId" element={<StudentDetailPage />} />
        <Route path="enroll" element={<EnrollmentPage />} />
        <Route path="collections" element={<CollectionPage />} />
        <Route path="dues" element={<DuesPage />} />
        <Route path="setup" element={<SetupPage />} />
        <Route
          path="*"
          element={
            <div className="stack">
              <h1>Page not found</h1>
              <p className="muted">The page you are looking for does not exist.</p>
            </div>
          }
        />
      </Route>
    </Routes>
  );
}
