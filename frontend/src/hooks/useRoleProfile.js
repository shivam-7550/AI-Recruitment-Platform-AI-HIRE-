import { useEffect, useState } from "react";
import { getCachedProfile, subscribeProfile } from "../services/profileStore";

export default function useRoleProfile(role, suppliedProfile) {
  const [profile, setProfile] = useState(() => suppliedProfile || getCachedProfile(role) || null);

  useEffect(() => {
    if (suppliedProfile) setProfile(suppliedProfile);
  }, [suppliedProfile]);

  useEffect(() => subscribeProfile(role, (next) => next && setProfile(next)), [role]);
  return profile;
}
