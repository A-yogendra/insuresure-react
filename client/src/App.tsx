import type { ReactNode } from "react";
import { Navigate, Route, Routes } from "react-router-dom";
import Shell from "./components/Shell";
import { Spinner } from "./components/ui";
import { homeFor, useAuth } from "./lib/auth";
import type { Role } from "./lib/types";
import { AdminDashboard, Audit, TablePageView, TablesIndex } from "./pages/admin/Admin";
import Buy from "./pages/customer/Buy";
import ClaimDetails from "./pages/customer/ClaimDetails";
import ClaimForm from "./pages/customer/ClaimForm";
import Claims from "./pages/customer/Claims";
import CustomerDashboard from "./pages/customer/Dashboard";
import { PayPolicy, PolicyDetailsPage, PolicyList, RenewPolicy } from "./pages/customer/Policies";
import Report from "./pages/customer/Report";
import { OfficerDashboard, Queue, Review } from "./pages/officer/Officer";
import { Login, Register } from "./pages/public/Auth";
import Landing from "./pages/public/Landing";
import PlanDetails from "./pages/public/PlanDetails";
import Plans from "./pages/public/Plans";

function RequireRole({ role, children }: { role: Role; children: ReactNode }) {
  const { user, loading } = useAuth();
  if (loading) return <div className="p-10"><Spinner /></div>;
  if (!user) return <Navigate to="/login" replace />;
  if (user.role !== role) return <Navigate to={homeFor(user.role)} replace />;
  return <>{children}</>;
}

export default function App() {
  return (
    <Routes>
      <Route path="/" element={<Landing />} />
      <Route path="/plans" element={<Plans />} />
      <Route path="/plans/:id" element={<PlanDetails />} />
      <Route path="/login" element={<Login />} />
      <Route path="/register" element={<Register />} />

      <Route path="/app" element={<RequireRole role="Customer"><Shell /></RequireRole>}>
        <Route index element={<CustomerDashboard />} />
        <Route path="policies" element={<PolicyList />} />
        <Route path="policies/:id" element={<PolicyDetailsPage />} />
        <Route path="policies/:id/pay" element={<PayPolicy />} />
        <Route path="policies/:id/renew" element={<RenewPolicy />} />
        <Route path="buy/:planId" element={<Buy />} />
        <Route path="claims" element={<Claims />} />
        <Route path="claims/new" element={<ClaimForm />} />
        <Route path="claims/:id" element={<ClaimDetails />} />
        <Route path="claims/:id/edit" element={<ClaimForm />} />
        <Route path="claims/:id/report" element={<Report />} />
      </Route>

      <Route path="/officer" element={<RequireRole role="Officer"><Shell /></RequireRole>}>
        <Route index element={<OfficerDashboard />} />
        <Route path="queue" element={<Queue />} />
        <Route path="claims/:id" element={<Review />} />
      </Route>

      <Route path="/admin" element={<RequireRole role="Admin"><Shell /></RequireRole>}>
        <Route index element={<AdminDashboard />} />
        <Route path="tables" element={<TablesIndex />} />
        <Route path="tables/:name" element={<TablePageView />} />
        <Route path="audit" element={<Audit />} />
      </Route>

      <Route path="*" element={<Navigate to="/" replace />} />
    </Routes>
  );
}
