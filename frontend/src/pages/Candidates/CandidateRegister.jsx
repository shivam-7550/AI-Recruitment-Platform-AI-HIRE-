import { useState } from "react";
import { Link, useNavigate } from "react-router-dom";
import { registerUser } from "../../services/authService";
import AuthShell from "../../components/AuthShell";
import Input from "../../components/Input";
import Button from "../../components/Button";
import GoogleSignIn from "../../components/GoogleSignIn";

function CandidateRegister() {
  const navigate = useNavigate();
  const [data, setData] = useState({ name: "", email: "", password: "", role: "User" });
  const [error, setError] = useState("");
  const [loading, setLoading] = useState(false);
  const change = ({ target }) => { setData((current) => ({ ...current, [target.name]: target.value })); setError(""); };
  const submit = async (event) => {
    event.preventDefault(); setError(""); setLoading(true);
    try { const payload = { ...data, name: data.name.trim(), email: data.email.trim().toLowerCase() }; const result = await registerUser(payload); navigate("/login", { state: { email: payload.email, role: result.role } }); }
    catch (requestError) { setError(requestError.message || "Registration failed. Please try again."); }
    finally { setLoading(false); }
  };
  return (
    <AuthShell eyebrow="Candidate account" title="Build a career that fits" subtitle="Create your profile, measure resume readiness, and discover roles matched to your skills.">
      {error && <p className="auth-alert">{error}</p>}
      <form className="auth-form" onSubmit={submit} noValidate>
        <Input name="name" label="Full name" placeholder="Your full name" value={data.name} onChange={change} autoComplete="name" minLength="2" maxLength="100" />
        <Input type="email" name="email" label="Email address" placeholder="you@example.com" value={data.email} onChange={change} autoComplete="email" />
        <Input type="password" name="password" label="Create password" placeholder="At least 8 characters" value={data.password} onChange={change} autoComplete="new-password" minLength="8" hint="Use 8+ characters with a mix of letters and numbers." />
        <Button text="Create candidate account" loading={loading} />
      </form>
      <GoogleSignIn role="User" onSuccess={(result) => navigate(result.role === "Company" ? "/company/dashboard" : "/user/dashboard", { replace: true })} onError={setError} />
      <p className="auth-terms">By continuing, you agree to keep your profile information accurate.</p>
      <p className="auth-footer">Already have an account? <Link to="/login">Sign in</Link></p>
      <div className="auth-switch">Hiring talent? <Link to="/register/company">Create a company account</Link></div>
    </AuthShell>
  );
}
export default CandidateRegister;
