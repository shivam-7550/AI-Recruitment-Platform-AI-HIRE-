import { useEffect, useState } from "react";
import { Link, useLocation, useNavigate } from "react-router-dom";
import { loginUser } from "../services/authService";
import AuthShell from "../components/AuthShell";
import Input from "../components/Input";
import Button from "../components/Button";
import GoogleSignIn from "../components/GoogleSignIn";

function Login() {
  const navigate = useNavigate();
  const location = useLocation();
  const [loginData, setLoginData] = useState({ email: location.state?.email || "", password: "" });
  const [error, setError] = useState("");
  const [loading, setLoading] = useState(false);
  const [challenge, setChallenge] = useState(null);
  const [code, setCode] = useState("");
  const [seconds, setSeconds] = useState(0);
  useEffect(() => {
    if (!challenge) return;
    const timer = setInterval(() => {
      const left = Math.max(0, Math.ceil((challenge.until - Date.now()) / 1000));
      setSeconds(left);
      if (!left) clearInterval(timer);
    }, 1000);
    return () => clearInterval(timer);
  }, [challenge]);
  const handleChange = ({ target }) => { setLoginData((current) => ({ ...current, [target.name]: target.value })); setError(""); };
  const completeLogin = (result) => {
      const routes = { User: "/user/dashboard", Company: "/company/dashboard", Admin: "/admin/dashboard" };
      const legacyReturnKey = `${"hire"}line-return-to`;
      const requested = location.state?.from?.pathname || sessionStorage.getItem("ai-hire-return-to") || sessionStorage.getItem(legacyReturnKey);
      sessionStorage.removeItem("ai-hire-return-to");
      sessionStorage.removeItem(legacyReturnKey);
      const prefix = result.role === "User" ? "/user/" : `/${result.role?.toLowerCase()}/`;
      navigate(requested?.startsWith(prefix) ? requested : routes[result.role] || "/", { replace: true });
  };
  const submit = async (verify) => {
    if (loading) return;
    setError(""); setLoading(true);
    try {
      const result = await loginUser(verify
        ? { challengeId: challenge.id, code }
        : { email: loginData.email.trim().toLowerCase(), password: loginData.password });
      if (result.requiresOtp) {
        setCode("");
        setSeconds(60);
        setChallenge({ id: result.challengeId, until: Date.now() + 60000 });
        return;
      }
      completeLogin(result);
    } catch (requestError) { setError(requestError.message || "We could not sign you in. Please try again."); }
    finally { setLoading(false); }
  };
  if (challenge) return (
    <AuthShell eyebrow="Email verification" title="Check your inbox" subtitle={`Enter the 6-digit code sent to ${loginData.email}. It expires in 5 minutes.`}>
      {error && <p className="auth-alert" role="alert">{error}</p>}
      <form className="auth-form" onSubmit={event => { event.preventDefault(); submit(true); }}>
        <label className="login-code">Verification code
          <input autoFocus autoComplete="one-time-code" inputMode="numeric" required
            pattern="[0-9]{6}" placeholder="000000" value={code} disabled={loading}
            onChange={event => { setCode(event.target.value.replace(/\D/g, "").slice(0, 6)); setError(""); }} />
        </label>
        <Button text="Verify and sign in" disabled={code.length !== 6} loading={loading} />
        <div className="auth-meta login-code-actions">
          <button type="button" disabled={loading || seconds > 0} onClick={() => submit(false)}>
            {seconds ? `Resend in ${seconds}s` : "Resend code"}
          </button>
          <button type="button" disabled={loading} onClick={() => {
            setChallenge(null); setCode(""); setError(""); setLoginData({ email: "", password: "" });
          }}>Change email</button>
        </div>
      </form>
    </AuthShell>
  );
  return (
    <AuthShell eyebrow="Secure account access" title="Welcome back" subtitle="Sign in to continue to your personalized hiring workspace.">
      {location.state?.role && !error && !loading && <p className="auth-alert" role="status">{location.state.message || "Account created successfully. Sign in to continue."}</p>}
      {error && <p className="auth-alert" role="alert">{error}</p>}
      <form className="auth-form" onSubmit={event => { event.preventDefault(); submit(false); }}>
        <Input type="email" name="email" label="Work email" placeholder="you@company.com" value={loginData.email} onChange={handleChange} autoComplete="email" />
        <Input type="password" name="password" label="Password" placeholder="Enter your password" value={loginData.password} onChange={handleChange} autoComplete="current-password" minLength="8" />
        <div className="auth-meta"><span>Your role is detected automatically</span><Link to="/">Back home</Link></div>
        <Button text="Continue" loading={loading} />
      </form>
      <GoogleSignIn existingPassword={loginData.password} onSuccess={completeLogin} onError={setError} />
      <p className="auth-footer">New to AI-Hire? <Link to="/register/candidate">Create an account</Link></p>
      <div className="auth-switch">Hiring for your team? <Link to="/register/company">Company signup</Link></div>
    </AuthShell>
  );
}
export default Login;
