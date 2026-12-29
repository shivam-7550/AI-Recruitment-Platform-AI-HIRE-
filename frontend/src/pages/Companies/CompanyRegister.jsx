import { useState } from "react";
import { Link, useNavigate } from "react-router-dom";
import { registerUser } from "../../services/authService";
import AuthShell from "../../components/AuthShell";
import Input from "../../components/Input";
import Button from "../../components/Button";
import GoogleSignIn from "../../components/GoogleSignIn";

function CompanyRegister() {
  const navigate = useNavigate();
  const [data, setData] = useState({ name: "", email: "", password: "", role: "Company" });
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
    <AuthShell eyebrow="Employer workspace" title="Hire with more signal" subtitle="Create your company account to post roles, screen applicants, and manage interviews in one place.">
      {error && <p className="auth-alert">{error}</p>}
      <form className="auth-form" onSubmit={submit} noValidate>
        <Input name="name" label="Company name" placeholder="Your organization" value={data.name} onChange={change} autoComplete="organization" minLength="2" maxLength="120" />
        <Input type="email" name="email" label="Work email" placeholder="name@company.com" value={data.email} onChange={change} autoComplete="email" />
        <Input type="password" name="password" label="Create password" placeholder="At least 8 characters" value={data.password} onChange={change} autoComplete="new-password" minLength="8" hint="Use 8+ characters with a mix of letters and numbers." />
        <Button text="Create company account" loading={loading} />
      </form>
      <GoogleSignIn role="Company" companyName={data.name} onSuccess={(result) => result.token ? navigate(result.role === "Company" ? "/company/dashboard" : "/user/dashboard", { replace: true }) : navigate("/login", { state: { role: result.role, message: result.message } })} onError={setError} />
      <p className="auth-terms">Company accounts may require administrator approval before jobs can be published.</p>
      <p className="auth-footer">Already registered? <Link to="/login">Sign in</Link></p>
      <div className="auth-switch">Looking for work? <Link to="/register/candidate">Candidate signup</Link></div>
    </AuthShell>
  );
}
export default CompanyRegister;
