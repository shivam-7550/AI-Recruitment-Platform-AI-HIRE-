import { Navigate } from "react-router-dom";

const dashboardRoutes = {
  User: "/user/dashboard",
  Company: "/company/dashboard",
  Admin: "/admin/dashboard",
};

export default function RoleDashboard({ role, children }) {
  const user = JSON.parse(sessionStorage.getItem("user") || "null");

  if (!user) return <Navigate to="/login" replace />;
  if (user.role !== role) {
    return <Navigate to={dashboardRoutes[user.role] || "/"} replace />;
  }

  return children;
}
