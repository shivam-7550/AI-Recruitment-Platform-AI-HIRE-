import { useEffect, useRef, useState } from "react";
import { googleSignIn } from "../services/authService";

let googleScript;
function loadGoogle() {
  if (window.google?.accounts?.id) return Promise.resolve();
  if (!googleScript) googleScript = new Promise((resolve, reject) => {
    const script = document.createElement("script");
    script.src = "https://accounts.google.com/gsi/client";
    script.async = true;
    script.onload = resolve;
    script.onerror = () => { googleScript = null; script.remove(); reject(new Error("Google sign-in could not load.")); };
    document.head.appendChild(script);
  });
  return googleScript;
}

export default function GoogleSignIn({ role, companyName, existingPassword, onSuccess, onError }) {
  const container = useRef(null);
  const options = useRef({ role, companyName, existingPassword, onSuccess, onError });
  const [enabled, setEnabled] = useState(false);
  const [busy, setBusy] = useState(false);
  const [attempt, setAttempt] = useState(0);
  useEffect(() => { options.current = { role, companyName, existingPassword, onSuccess, onError }; }, [role, companyName, existingPassword, onSuccess, onError]);

  useEffect(() => {
    let active = true;
    (async () => {
      try {
        const response = await fetch("/api/auth/google/config", { credentials: "include", cache: "no-store" });
        if (!response.ok) return;
        const config = await response.json();
        if (!active || !config.enabled) return;
        setEnabled(true);
        await loadGoogle();
        if (!active || !container.current) return;
        window.google.accounts.id.initialize({ client_id: config.clientId, nonce: config.nonce, callback: async ({ credential }) => {
          if (!active) return;
          setBusy(true);
          try {
            const current = options.current;
            const result = await googleSignIn(credential, { role: current.role, companyName: current.companyName, existingPassword: current.existingPassword });
            if (active) current.onSuccess(result);
          } catch (error) {
            if (active) { options.current.onError(error.message); setAttempt((value) => value + 1); }
          } finally { if (active) setBusy(false); }
        } });
        container.current.replaceChildren();
        window.google.accounts.id.renderButton(container.current, { theme: "outline", size: "large", text: "continue_with", shape: "rectangular", width: Math.min(400, container.current.clientWidth || 350) });
      } catch (error) { if (active) options.current.onError(error.message); }
    })();
    return () => { active = false; };
  }, [attempt]);

  return <div className="auth-google" hidden={!enabled}><div className="auth-google-divider"><span>or</span></div><div ref={container} aria-busy={busy} style={{ pointerEvents: busy ? "none" : "auto" }} />{busy && <p role="status">Signing in with Google…</p>}{role === "Company" && <p className="auth-terms">Enter your company name above before continuing.</p>}</div>;
}
