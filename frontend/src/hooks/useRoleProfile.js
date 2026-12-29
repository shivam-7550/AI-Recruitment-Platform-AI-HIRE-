import { useEffect, useState } from "react";
import { getCachedProfile, subscribeProfile } from "../services/profileStore";

export default function useRoleProfile(role, suppliedProfile) {
  const [profile, setProfile] = useState(() => suppliedProfile || getCachedProfile(role) || null);

  const [previous, setPrevious] = useState(suppliedProfile);
  if (suppliedProfile !== previous) {
    setPrevious(suppliedProfile);
    if (suppliedProfile) setProfile(suppliedProfile);
  }

  useEffect(() => subscribeProfile(role, (next) => next && setProfile(next)), [role]);
  return profile;
}
