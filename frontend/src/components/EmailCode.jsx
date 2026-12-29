import { useEffect, useState } from "react";
import AuthShell from "./AuthShell";
import Button from "./Button";

export default function EmailCode({ challenge, email, error, setError, loading, registration, onVerify, onResend, onChangeEmail }) {
  const [code, setCode] = useState("");
  const [seconds, setSeconds] = useState(60);
  useEffect(() => {
    if (!challenge) return;
    const timer = setInterval(() => {
      const left = Math.max(0, Math.ceil((challenge.until - Date.now()) / 1000));
      setSeconds(left);
      if (!left) clearInterval(timer);
    }, 1000);
    return () => clearInterval(timer);
  }, [challenge]);
  return (
    <AuthShell eyebrow="Email verification" title="Check your inbox" subtitle={`Enter the 6-digit code sent to ${email}. It expires in 5 minutes.`}>
      {error && <p className="auth-alert" role="alert">{error}</p>}
      <form className="auth-form" onSubmit={event => { event.preventDefault(); onVerify(code); }}>
        <label className="login-code">Verification code
          <input autoFocus autoComplete="one-time-code" inputMode="numeric" required
            pattern="[0-9]{6}" placeholder="000000" value={code} disabled={loading}
            onChange={event => { setCode(event.target.value.replace(/\D/g, "").slice(0, 6)); setError(""); }} />
        </label>
        <Button text={registration ? "Verify and create account" : "Verify and sign in"} disabled={code.length !== 6} loading={loading} />
        <div className="auth-meta login-code-actions">
          <button type="button" disabled={loading || seconds > 0} onClick={() => onResend()}>
            {seconds ? `Resend in ${seconds}s` : "Resend code"}
          </button>
          <button type="button" disabled={loading} onClick={onChangeEmail}>Change email</button>
        </div>
      </form>
    </AuthShell>
  );
}
