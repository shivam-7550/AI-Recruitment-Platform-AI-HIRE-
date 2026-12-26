export const PROFILE_UPDATED_EVENT = "ai-hire:profile-updated";

function sessionUser() {
  try { return JSON.parse(sessionStorage.getItem("user") || "null") || {}; }
  catch { return {}; }
}

function key(role) {
  const user = sessionUser();
  return `ai-hire-profile:${role || user.role || "unknown"}:${user.id || "anonymous"}`;
}

export function getCachedProfile(role) {
  try { return JSON.parse(localStorage.getItem(key(role)) || "null") || null; }
  catch { return null; }
}

export function publishProfile(role, profile) {
  if (!profile) return profile;
  const previous = getCachedProfile(role) || {};
  const next = { ...previous, ...profile };
  localStorage.setItem(key(role), JSON.stringify(next));

  const user = sessionUser();
  const sessionPatch = role === "User"
    ? { name: next.name || user.name, designation: next.professionalHeadline || next.currentJobTitle || user.designation, photoUrl: next.photoUrl || user.photoUrl }
    : role === "Admin"
      ? { name: next.name || user.name, designation: next.designation || user.designation, photoUrl: next.photoUrl || user.photoUrl }
      : { companyName: next.companyName, industry: next.industry, companyId: next.id };
  sessionStorage.setItem("user", JSON.stringify({ ...user, ...sessionPatch }));

  window.dispatchEvent(new CustomEvent(PROFILE_UPDATED_EVENT, { detail: { role, profile: next } }));
  return next;
}

export function subscribeProfile(role, callback) {
  const onUpdate = (event) => {
    if (!event.detail?.role || event.detail.role === role) callback(event.detail?.profile || getCachedProfile(role));
  };
  const onStorage = (event) => {
    if (event.key === key(role)) callback(getCachedProfile(role));
  };
  window.addEventListener(PROFILE_UPDATED_EVENT, onUpdate);
  window.addEventListener("storage", onStorage);
  return () => {
    window.removeEventListener(PROFILE_UPDATED_EVENT, onUpdate);
    window.removeEventListener("storage", onStorage);
  };
}
