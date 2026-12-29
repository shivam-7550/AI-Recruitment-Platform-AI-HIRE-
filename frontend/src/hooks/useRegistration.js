import { useState } from "react";
import { useNavigate } from "react-router-dom";
import { registerUser } from "../services/authService";

export default function useRegistration(data) {
  const navigate = useNavigate();
  const [error, setError] = useState("");
  const [loading, setLoading] = useState(false);
  const [challenge, setChallenge] = useState(null);

  async function request(code) {
    if (loading) return;
    setError("");
    setLoading(true);
    const email = data.email.trim().toLowerCase();
    try {
      const result = await registerUser(code
        ? { challengeId: challenge.id, code }
        : { ...data, name: data.name.trim(), email });
      if (result.requiresOtp) {
        setChallenge({ id: result.challengeId, email, until: Date.now() + 60000 });
        return;
      }
      const message = result.role === "Company"
        ? "Company registered. Please wait for administrator approval before signing in."
        : "Account created successfully. Sign in to continue.";
      navigate("/login", { replace: true, state: { email, role: result.role, message } });
    } catch (err) {
      setError(err.message || "Registration failed. Please try again.");
    } finally {
      setLoading(false);
    }
  }

  return {
    challenge, error, setError, loading,
    submit(event) { event.preventDefault(); return request(); },
    verify: request,
    resend: () => request(),
    edit() { setChallenge(null); setError(""); },
  };
}
