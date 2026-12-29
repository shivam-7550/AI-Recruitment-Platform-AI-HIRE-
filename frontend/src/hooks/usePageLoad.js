import { useEffect, useEffectEvent } from "react";

// Start a request once per resource key. Skip work if the page unmounts
// or the key changes before the request starts.
export default function usePageLoad(key, load) {
  const start = useEffectEvent(load);
  useEffect(() => {
    if (key == null) return;
    let active = true;
    queueMicrotask(() => {
      if (active) start();
    });
    return () => { active = false; };
  }, [key]);
}
