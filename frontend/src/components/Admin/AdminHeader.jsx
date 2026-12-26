import { useEffect, useState } from "react";
import { Search, X } from "lucide-react";

import NotificationBell from "../notifications/NotificationBell";
import useRoleProfile from "../../hooks/useRoleProfile";
import { publishProfile } from "../../services/profileStore";
import { adminApi } from "../../services/api";

import "../../styles/AdminCSS/AdminHeader.css";

export default function AdminHeader({
  title = "Dashboard",
  subtitle = "Welcome back, Admin! Here's what's happening today.",
  query = "",
  onQueryChange,
  notifications = [],
  onNotificationsChange,
}) {
  const session = JSON.parse(sessionStorage.getItem("user") || "null");
  const sharedProfile = useRoleProfile("Admin");
  const [showProfile, setShowProfile] = useState(false);
  const [name, setName] = useState(sharedProfile?.name || session?.name || "Admin User");
  const [designation, setDesignation] = useState(sharedProfile?.designation || session?.designation || "Platform Administrator");
  const [saving, setSaving] = useState(false);

  useEffect(() => {
    adminApi.profile().catch(() => {});
  }, []);

  useEffect(() => {
    if (!sharedProfile) return;
    setName(sharedProfile.name || session?.name || "Admin User");
    setDesignation(sharedProfile.designation || "Platform Administrator");
  }, [sharedProfile, session?.name]);

  const adminName = sharedProfile?.name || session?.name || "Admin User";
  const adminDesignation = sharedProfile?.designation || session?.designation || "Platform Administrator";

  const initials =
    adminName
      ?.split(" ")
      .filter(Boolean)
      .map((name) => name.charAt(0))
      .slice(0, 2)
      .join("")
      .toUpperCase() || "A";

  return (
    <header className="admin-header">
      {/* =====================================================
          TITLE
      ====================================================== */}

      <div className="admin-header-title">
        <span>Admin Workspace</span>

        <h1>{title}</h1>

        <p>{subtitle}</p>
      </div>

      {/* =====================================================
          SEARCH
      ====================================================== */}

      <label className="admin-header-search">
        <Search size={18} />

        <input
          type="text"
          value={query}
          onChange={(event) => onQueryChange?.(event.target.value)}
          placeholder="Search anything..."
        />
      </label>

      {/* =====================================================
          NOTIFICATION
      ====================================================== */}

      <div className="admin-header-notification">
        <NotificationBell
          portalRole="Admin"
          maxItems={8}
          onNotificationsChange={onNotificationsChange}
          resolveRoute={(notification) =>
            notification?.type === "CompanyRegistered"
              ? "/admin/companies"
              : notification?.jobId
                ? "/admin/jobs"
                : "/admin/dashboard"
          }
        />
      </div>

      {/* =====================================================
          ADMIN PROFILE
      ====================================================== */}

      <button type="button" className="admin-header-user" onClick={() => setShowProfile((value) => !value)}>
        <div className="admin-header-avatar">{initials}</div>

        <div className="admin-header-user-info">
          <strong>{adminName}</strong>
          <small>{adminDesignation}</small>
        </div>
      </button>

      {showProfile && (
        <div className="admin-header-profile-panel">
          <div><strong>Admin profile</strong><button type="button" onClick={() => setShowProfile(false)} aria-label="Close profile"><X /></button></div>
          <label><span>Name</span><input value={name} onChange={(event) => setName(event.target.value)} /></label>
          <label><span>Designation</span><input value={designation} onChange={(event) => setDesignation(event.target.value)} /></label>
          <button type="button" className="admin-header-profile-save" disabled={saving} onClick={async () => {
            const next = { name: name.trim() || "Admin User", designation: designation.trim() || "Platform Administrator" };
            setSaving(true);
            try { await adminApi.updateProfile(next); setShowProfile(false); }
            catch { publishProfile("Admin", next); }
            finally { setSaving(false); }
          }}>{saving ? "Saving..." : "Save profile"}</button>
        </div>
      )}
    </header>
  );
}
