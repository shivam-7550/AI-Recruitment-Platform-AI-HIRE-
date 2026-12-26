import "../styles/button.css";

function Button({ text, type = "submit", onClick, loading = false, disabled = false }) {
  return (
    <button className="btn" type={type} onClick={onClick} disabled={disabled || loading}>
      {loading && <span className="btn-spinner" aria-hidden="true" />}
      {loading ? "Please wait..." : text}
    </button>
  );
}

export default Button;
