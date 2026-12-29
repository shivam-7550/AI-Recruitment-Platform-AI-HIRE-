import EmailCode from "../../components/EmailCode";
import useRegistration from "../../hooks/useRegistration";
import { useState } from "react";
import { Link, useNavigate } from "react-router-dom";
import AuthShell from "../../components/AuthShell";
import Input from "../../components/Input";
import Button from "../../components/Button";
import GoogleSignIn from "../../components/GoogleSignIn";

function CandidateRegister() {
  const navigate = useNavigate();
  const [data, setData] = useState({ name: "", email: "", password: "", role: "User" });
  const { challenge, error, setError, loading, submit, verify, resend, edit } = useRegistration(data);
  const change = ({ target }) => {
    setData(current => ({ ...current, [target.name]: target.value }));
    setError("");
  };
  if (challenge) return (
    <EmailCode key={challenge.id} registration challenge={challenge} email={challenge.email}
      loading={loading} error={error} setError={setError}
      onVerify={verify} onResend={resend} onChangeEmail={edit} />
  );
  return (
    <AuthShell eyebrow="Candidate account" title="Build a career that fits" subtitle="Create your profile, measure resume readiness, and discover roles matched to your skills.">
      {error && <p className="auth-alert" role="alert">{error}</p>}
      <form className="auth-form" onSubmit={submit}>
        <Input disabled={loading} name="name" label="Full name" placeholder="Your full name" value={data.name} onChange={change} autoComplete="name" minLength="2" maxLength="100" />
        <Input disabled={loading} type="email" name="email" label="Email address" placeholder="you@example.com" value={data.email} onChange={change} autoComplete="email" />
        <Input disabled={loading} type="password" name="password" label="Create password" placeholder="At least 8 characters" value={data.password} onChange={change} autoComplete="new-password" minLength="8" hint="Use 8+ characters with a mix of letters and numbers." />
        <p className="auth-terms">We?ll email you a code to verify your address before creating your account.</p>
        <Button text="Register and send code" loading={loading} />
      </form>
      <GoogleSignIn role="User" onSuccess={(result) => navigate(result.role === "Company" ? "/company/dashboard" : "/user/dashboard", { replace: true })} onError={setError} />
      <p className="auth-terms">By continuing, you agree to keep your profile information accurate.</p>
      <p className="auth-footer">Already have an account? <Link to="/login">Sign in</Link></p>
      <div className="auth-switch">Hiring talent? <Link to="/register/company">Create a company account</Link></div>
    </AuthShell>
  );
}
export default CandidateRegister;
