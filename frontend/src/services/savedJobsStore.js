function key(user) {
  return `ai-hire-saved-jobs-${user?.userId || user?.id || user?.email || "candidate"}`;
}

function legacyKey(user) {
  return `${"hire"}line-saved-jobs-${user?.userId || user?.email || "candidate"}`;
}

export function localSavedJobIds(user) {
  try {
    const current = localStorage.getItem(key(user));
    const legacy = localStorage.getItem(legacyKey(user));
    const ids = JSON.parse(current || legacy || "[]");
    if (!current && legacy) localStorage.setItem(key(user), JSON.stringify(ids));
    return ids;
  } catch {
    return [];
  }
}

export function writeLocalSavedJobIds(user, ids) {
  localStorage.setItem(key(user), JSON.stringify([...new Set(ids)]));
}

export function mergeSavedJobIds(user, serverItems = []) {
  const ids = [
    ...new Set([
      ...localSavedJobIds(user),
      ...serverItems.map((item) => item.jobId),
    ]),
  ];
  writeLocalSavedJobIds(user, ids);
  return ids;
}
