import { Link } from "react-router-dom";
import { useState } from "react";
import {
  ArrowRight, BadgeCheck, BarChart3, BrainCircuit, BriefcaseBusiness,
  CalendarCheck2, Check, FileSearch, Menu, MessageSquareText, ScanSearch,
  ShieldCheck, Sparkles, Target, TrendingUp, Upload, UserCheck, Users, WandSparkles,
} from "lucide-react";
import BrandLogo from "../components/BrandLogo";
import "../styles/landing.css";

const successStories = [
  { initials: "AS", name: "Aarav Sharma", role: "Graduate Engineer", detail: "Campus to career", score: "92% match", tone: "cyan" },
  { initials: "NK", name: "Nisha Kapoor", role: "Data Analyst", detail: "First role secured", score: "89% match", tone: "violet" },
  { initials: "RM", name: "Rahul Mehta", role: "Product Associate", detail: "Career switch", score: "94% match", tone: "coral" },
];

const intelligence = [
  [ScanSearch, "Explainable ATS score", "See matched skills, missing keywords and resume-readiness signals—not a mysterious number."],
  [BrainCircuit, "AI talent matching", "Compare real experience and skills against the role requirements in seconds."],
  [WandSparkles, "Resume improvement", "Get practical suggestions that strengthen clarity without inventing experience."],
  [ShieldCheck, "Human-led decisions", "AI supports the review. Recruiters stay responsible for every hiring decision."],
  [CalendarCheck2, "Interview workflow", "Move shortlisted candidates into structured interviews without losing context."],
  [BarChart3, "Hiring intelligence", "Understand applications, stage movement and team activity from one workspace."],
];

const journey = [
  [Upload, "Build your profile", "Upload a resume and let AI-Hire organize your career evidence."],
  [Target, "Discover strong matches", "Find roles aligned with your skills, goals and experience."],
  [MessageSquareText, "Connect and interview", "Stay updated, talk to recruiters and manage every interview."],
  [BadgeCheck, "Celebrate the offer", "Track progress from application to your next career milestone."],
];

function Landing() {
  const [contactStatus, setContactStatus] = useState("");
  const [sendingContact, setSendingContact] = useState(false);

  async function submitContact(event) {
    event.preventDefault();
    const form = event.currentTarget;
    setSendingContact(true);
    setContactStatus("");
    try {
      const response = await fetch("/api/contact", { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(Object.fromEntries(new FormData(form))) });
      if (!response.ok) {
        if (response.status === 429) throw new Error("Too many enquiries. Please try again later.");
        const error = await response.json().catch(() => ({}));
        throw new Error(error.message || Object.values(error.errors || {}).flat().join(" ") || "Unable to submit enquiry. Please try again.");
      }
      const result = await response.json();
      setContactStatus(result.message);
      form.reset();
    } catch (error) { setContactStatus(error.message); }
    finally { setSendingContact(false); }
  }
  return (
    <div className="landing-page">
      <header className="landing-nav">
        <Link className="landing-brand" to="/" aria-label="AI-Hire home"><BrandLogo context="Intelligent hiring platform" /></Link>
        <nav aria-label="Main navigation">
          <a href="#intelligence">AI intelligence</a>
          <a href="#success">Success stories</a>
          <a href="#journey">How it works</a>
          <a href="#contact">Contact us</a>
        </nav>
        <div className="landing-nav-actions">
          <Link className="landing-login" to="/login">Log in</Link>
          <Link className="landing-button small" to="/register/candidate">Get started <ArrowRight /></Link>
        </div>
        <button className="landing-menu" type="button" aria-label="Open navigation"><Menu /></button>
      </header>

      <main>
        <section className="landing-hero">
          <div className="hero-copy">
            <div className="hero-kicker"><Sparkles /> AI that connects talent with opportunity</div>
            <h1>Your skills.<br /><span>The right opportunity.</span><br />One smarter journey.</h1>
            <p>AI-Hire brings candidates and hiring teams together with explainable ATS scoring, intelligent job matching and a clear recruitment workflow.</p>
            <div className="hero-actions">
              <Link className="landing-button" to="/register/candidate">Find your next role <ArrowRight /></Link>
              <Link className="landing-button secondary" to="/register/company">Start hiring talent</Link>
            </div>
            <div className="hero-proof">
              <span><Check /> Transparent matching</span>
              <span><Check /> Human-reviewed hiring</span>
              <span><Check /> Candidate-first experience</span>
            </div>
          </div>

          <div className="hero-visual">
            <img src="/ai-hire-success-hero.jpg" alt="Students and professionals celebrating new job opportunities through AI-powered hiring" fetchPriority="high" decoding="async" />
            <div className="hero-match-card">
              <div><BrainCircuit /><span><small>AI role match</small><strong>Excellent fit</strong></span></div>
              <b>94%</b>
              <i><span /></i>
              <p><BadgeCheck /> Skills and experience verified</p>
            </div>
            <div className="hero-hired-card"><UserCheck /><span><strong>Offer accepted!</strong><small>Career milestone unlocked</small></span></div>
          </div>
        </section>

        <section className="landing-signal-bar" aria-label="AI-Hire platform highlights">
          <div><BrainCircuit /><span><strong>AI-assisted</strong><small>Evidence-based matching</small></span></div>
          <div><FileSearch /><span><strong>ATS-ready</strong><small>Resume clarity insights</small></span></div>
          <div><Users /><span><strong>Built for everyone</strong><small>Students, professionals and teams</small></span></div>
          <div><ShieldCheck /><span><strong>Human-first</strong><small>People make final decisions</small></span></div>
        </section>

        <section className="landing-intelligence" id="intelligence">
          <div className="section-heading">
            <p><Sparkles /> Recruitment intelligence</p>
            <h2>AI insights that are useful,<br />clear and responsible.</h2>
            <span>Move beyond keyword-only hiring. AI-Hire gives both sides the context they need to take the next confident step.</span>
          </div>
          <div className="intelligence-grid">
            {intelligence.map(([Icon, title, description], index) => (
              <article key={title} className={`intelligence-card intelligence-card-${index + 1}`}>
                <div><Icon /></div><small>0{index + 1}</small><h3>{title}</h3><p>{description}</p>
              </article>
            ))}
          </div>
        </section>

        <section className="landing-success" id="success">
          <div className="success-copy">
            <p className="section-label"><TrendingUp /> Career momentum</p>
            <h2>From “applied” to<br /><span>“you’re hired!”</span></h2>
            <p>Every successful hire begins with a fair chance to be understood. Candidate profiles surface relevant evidence so recruiters can focus on potential—not formatting.</p>
            <ul>
              <li><BadgeCheck /> Role-specific match explanation</li>
              <li><BadgeCheck /> Actionable resume feedback</li>
              <li><BadgeCheck /> Application and interview updates</li>
            </ul>
          </div>
          <div className="success-board">
            <header><div><span className="live-dot" /> Recent career wins</div><small>Success showcase</small></header>
            {successStories.map((story) => (
              <article key={story.name}>
                <i className={story.tone}>{story.initials}</i>
                <span><strong>{story.name}</strong><small>{story.role} · {story.detail}</small></span>
                <em><BadgeCheck /> Hired</em><b>{story.score}</b>
              </article>
            ))}
            <footer><Sparkles /><span><strong>Better signals. Better conversations.</strong><small>AI assists; people connect.</small></span></footer>
          </div>
        </section>

        <section className="landing-journey" id="journey">
          <div className="section-heading centered">
            <p><BriefcaseBusiness /> Your hiring journey</p>
            <h2>Four clear steps to the next opportunity</h2>
          </div>
          <div className="journey-grid">
            {journey.map(([Icon, title, description], index) => (
              <article key={title}><span>0{index + 1}</span><div><Icon /></div><h3>{title}</h3><p>{description}</p></article>
            ))}
          </div>
        </section>

        <section className="landing-ai-note">
          <div className="ai-note-icon"><BrainCircuit /></div>
          <div><p>Responsible AI note</p><h2>Technology should widen opportunity—not make the final call.</h2></div>
          <p>AI-Hire uses explainable job-related signals to support candidates and recruiters. Match scores and suggestions are decision support, always subject to human review.</p>
        </section>

        <section className="landing-cta">
          <div><p>Ready for what’s next?</p><h2>Find talent. Find work.<br />Move forward with clarity.</h2></div>
          <div><Link className="landing-button light" to="/register/candidate">Create candidate account <ArrowRight /></Link><Link className="landing-button ghost" to="/register/company">Join as an employer</Link></div>
        </section>
        <section id="contact" className="landing-contact">
          <div>
            <p className="section-label"><MessageSquareText /> Contact us</p>
            <h2>How can we help?</h2>
            <p>Questions about applying, hiring or using AI-Hire? Send us a message.</p>
          </div>
          <form className="landing-contact-form" onSubmit={submitContact}>
            <label>Full name<input name="name" autoComplete="name" required maxLength={150} placeholder="Your name" /></label>
            <label>Email address<input name="email" type="email" autoComplete="email" required maxLength={254} placeholder="you@example.com" /></label>
            <label className="contact-full">Subject<input name="subject" required maxLength={150} placeholder="What is your question about?" /></label>
            <label className="contact-full">Message<textarea name="message" required minLength={10} maxLength={4000} rows={5} placeholder="Tell us how we can help" /></label>
            <label className="contact-honeypot" aria-hidden="true">Website<input name="website" tabIndex={-1} autoComplete="off" /></label>
            <p className="contact-full contact-note">We use your contact details to respond to this enquiry.</p>
            <button type="submit" className="landing-button" disabled={sendingContact}>{sendingContact ? "Sending..." : "Send message"}<ArrowRight /></button>
            {contactStatus && <p role="status" className="contact-full contact-result">{contactStatus}</p>}
          </form>
        </section>
      </main>

      <footer className="landing-footer">
        <Link to="/"><BrandLogo context="Intelligent hiring platform" /></Link>
        <p>AI-powered matching. Human-centered hiring.</p>
        <nav><a href="#intelligence">AI intelligence</a><a href="#success">Success</a><a href="#journey">Process</a></nav>
        <span>© 2026 AI-Hire</span>
      </footer>
    </div>
  );
}

export default Landing;
