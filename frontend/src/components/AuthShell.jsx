import { Link } from "react-router-dom";
import { CheckCircle2, ShieldCheck, Sparkles } from "lucide-react";
import BrandLogo from "./BrandLogo";
import "../styles/auth.css";

function AuthShell({ eyebrow, title, subtitle, children }) {
  return (
    <main className="auth-page">
      <section className="auth-story" aria-label="AI-Hire benefits">
        <Link className="auth-brand" to="/">
          <BrandLogo light context="Intelligent hiring platform" />
        </Link>
        <div className="auth-story-copy">
          <p className="auth-kicker"><Sparkles size={16} /> Smarter hiring, human decisions</p>
          <h2>Turn every application into a clear next step.</h2>
          <p>Match talent to roles, understand ATS readiness, and move the right people through one focused workspace.</p>
          <ul>
            <li><CheckCircle2 /> Explainable skill-match scoring</li>
            <li><CheckCircle2 /> Actionable resume improvement insights</li>
            <li><CheckCircle2 /> End-to-end application tracking</li>
          </ul>
        </div>
        <p className="auth-trust"><ShieldCheck size={17} /> Your credentials are encrypted and securely handled.</p>
      </section>
      <section className="auth-form-panel">
        <div className="auth-card">
          <p className="auth-eyebrow">{eyebrow}</p>
          <h1>{title}</h1>
          <p className="auth-subtitle">{subtitle}</p>
          {children}
        </div>
      </section>
    </main>
  );
}

export default AuthShell;
