import "../styles/brand.css";

export default function BrandLogo({ compact = false, light = false, context }) {
  return (
    <span className={`brand-logo ${compact ? "brand-logo-compact" : ""} ${light ? "brand-logo-light" : ""}`}>
      <span className="brand-logo-mark"><img src="/ai-hire-mark.png" alt="" aria-hidden="true" /></span>
      {!compact && (
        <span className="brand-logo-copy">
          <strong>AI-Hire <em>AI</em></strong>
          <small>{context || "Intelligent hiring platform"}</small>
        </span>
      )}
    </span>
  );
}
