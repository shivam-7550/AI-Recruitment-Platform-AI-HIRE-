import EmailCode from "../../components/EmailCode";
import useRegistration from "../../hooks/useRegistration";
import { useState } from "react";
import { Link, useNavigate } from "react-router-dom";
import AuthShell from "../../components/AuthShell";
import Input from "../../components/Input";
import Button from "../../components/Button";
import GoogleSignIn from "../../components/GoogleSignIn";

function CompanyRegister() {
  const navigate = useNavigate();
  const [data, setData] = useState({ name: "", email: "", password: "", role: "Company" });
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
    <AuthShell eyebrow="Employer workspace" title="Hire with more signal" subtitle="Create your company account to post roles, screen applicants, and manage interviews in one place.">
      {error && <p className="auth-alert" role="alert">{error}</p>}
      <form className="auth-form" onSubmit={submit}>
        <Input disabled={loading} name="name" label="Company name" placeholder="Your organization" value={data.name} onChange={change} autoComplete="organization" minLength="2" maxLength="120" />
        <Input disabled={loading} type="email" name="email" label="Work email" placeholder="name@company.com" value={data.email} onChange={change} autoComplete="email" />
        <Input disabled={loading} type="password" name="password" label="Create password" placeholder="At least 8 characters" value={data.password} onChange={change} autoComplete="new-password" minLength="8" hint="Use 8+ characters with a mix of letters and numbers." />
        <p className="auth-terms">We?ll email you a code to verify your address before creating your account.</p>
        <Button text="Register and send code" loading={loading} />
      </form>
      <GoogleSignIn role="Company" companyName={data.name} onSuccess={(result) => result.token ? navigate(result.role === "Company" ? "/company/dashboard" : "/user/dashboard", { replace: true }) : navigate("/login", { state: { role: result.role, message: result.message } })} onError={setError} />
      <p className="auth-terms">Company accounts may require administrator approval before jobs can be published.</p>
      <p className="auth-footer">Already registered? <Link to="/login">Sign in</Link></p>
      <div className="auth-switch">Looking for work? <Link to="/register/candidate">Candidate signup</Link></div>
    </AuthShell>
  );
}
export default CompanyRegister;
