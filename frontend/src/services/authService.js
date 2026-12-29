const BASE_URL = "/api/auth";

// ==========================================
// Helper: Parse API Response
// ==========================================

async function parseResponse(response) {
  const contentType = response.headers.get("content-type") || "";

  if (contentType.includes("application/json") || contentType.includes("+json")) {
    return await response.json();
  }

  const text = await response.text();

  return text ? { message: text } : {};
}

// ==========================================
// Register
// ==========================================

export async function registerUser(userData) {
  const verifying = Boolean(userData.challengeId);
  const response = await fetch(`${BASE_URL}/register${verifying ? "/verify" : ""}`, {
    method: "POST",

    headers: {
      "Content-Type": "application/json",
    },

    body: JSON.stringify(userData),
    credentials: "include",
  });

  const data = await parseResponse(response);

  if (!response.ok) {
    const fallback = response.status === 429
      ? "Too many requests. Please wait a minute and try again."
      : "Registration failed. Please try again.";
    throw new Error(contentIsJson(response) && data?.message || fallback);
  }

  if (!(data.requiresOtp && data.challengeId) && !(data.success && data.role))
    throw new Error("Registration could not be confirmed. Please try again.");
  return data;
}

// ==========================================
// Login
// ==========================================

export async function loginUser(userData) {
  const verifying = Boolean(userData.challengeId);
  const response = await fetch(`${BASE_URL}/login${verifying ? "/verify" : ""}`, {
    method: "POST",

    headers: {
      "Content-Type": "application/json",
    },

    body: JSON.stringify(userData),
    credentials: "include",
  });

  const data = await parseResponse(response);

  if (!response.ok) {
    const detail = data?.message || data?.Message || data?.title || "";
    if (response.status === 429 || response.status === 503) {
      throw new Error(data?.message && contentIsJson(response) ? data.message : "Sign-in is busy. Please wait a minute and try again.");
    }
    if (response.status === 401) {
      if (verifying) throw new Error("Invalid or expired code. Try the latest code or request another.");
      throw new Error(detail.includes("not approved")
        ? "Company account is not approved yet."
        : "Check your email and password and try again.");
    }
    if (/IDX10720|IDX10653|JWT Key is missing/i.test(detail)) {
      throw new Error("Sign-in is unavailable. The administrator needs to check the JWT signing key.");
    }
    throw new Error(`Sign-in failed (HTTP ${response.status}). Please try again later.`);
  }

  if (!verifying && data.requiresOtp && data.challengeId) return data;
  if (!data.token) throw new Error("Could not start your session. Please try again.");
  storeAuthSession(data);
  return data;
}

function contentIsJson(response) {
  return response.headers.get("content-type")?.includes("application/json");
}

export async function googleSignIn(credential, options = {}) {
  const response = await fetch(`${BASE_URL}/google`, { method: "POST", headers: { "Content-Type": "application/json" }, credentials: "include", body: JSON.stringify({ credential, ...options }) });
  const data = await parseResponse(response);
  if (!response.ok) throw new Error(data.message || data.title || "Google sign-in failed.");
  if (data.token) storeAuthSession(data);
  return data;
}

function storeAuthSession(data) {
  // ==========================================
  // Store Authentication Information
  // ==========================================

  if (data?.token) {
    sessionStorage.setItem("accessToken", data.token);
  }

  // ==========================================
  // Store User Information
  // ==========================================

  sessionStorage.setItem(
    "user",
    JSON.stringify({
      id: data.userId,
      name: data.name,
      email: data.email,
      role: data.role,
    }),
  );

}

// ==========================================
// Refresh Access Token
// ==========================================

export async function refreshAccessToken() {
  const response = await fetch(`${BASE_URL}/refresh`, {
    method: "POST",
    credentials: "include",
  });

  const data = await parseResponse(response);

  if (!response.ok) {
    clearAuthSession();

    throw new Error(data?.message || data?.title || "Refresh token expired.");
  }

  // ==========================================
  // Store Rotated Tokens
  // ==========================================

  if (data?.token) {
    sessionStorage.setItem("accessToken", data.token);
  }

  if (data?.refreshToken) {
    sessionStorage.setItem("refreshToken", data.refreshToken);
  }

  // ==========================================
  // Update User
  // ==========================================

  const existingUser = JSON.parse(sessionStorage.getItem("user") || "null");

  sessionStorage.setItem(
    "user",
    JSON.stringify({
      ...existingUser,

      id: data.userId ?? existingUser?.id,

      name: data.name ?? existingUser?.name,

      email: data.email ?? existingUser?.email,

      role: data.role ?? existingUser?.role,
    }),
  );

  return data;
}

// ==========================================
// Logout
// ==========================================

export async function logoutUser() {
  try {
    await fetch(`${BASE_URL}/logout`, {
      method: "POST",
      credentials: "include",
    });
  } finally {
    clearAuthSession();
  }
}

// ==========================================
// Clear Authentication Session
// ==========================================

export function clearAuthSession() {
  sessionStorage.removeItem("user");

  sessionStorage.removeItem("accessToken");
}
