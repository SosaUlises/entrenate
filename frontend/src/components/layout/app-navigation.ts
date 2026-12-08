export type AppNavSection = "train" | "coach" | "activity";

export type AppNavItem = {
  href: string;
  id: AppNavSection;
  label: string;
};

export const APP_NAV_ITEMS: readonly AppNavItem[] = [
  { href: "/routines", id: "train", label: "Entrenar" },
  { href: "/home", id: "coach", label: "Coach" },
  { href: "/progress", id: "activity", label: "Mi actividad" },
];

function normalizePathname(pathname: string): string {
  if (!pathname) return "/";
  return pathname.length > 1 && pathname.endsWith("/")
    ? pathname.slice(0, -1)
    : pathname;
}

function matchesSegment(pathname: string, root: string): boolean {
  return pathname === root || pathname.startsWith(`${root}/`);
}

export function isCoachHomePath(pathname: string): boolean {
  const normalized = normalizePathname(pathname);
  return normalized === "/" || normalized === "/home";
}

export function isExerciseProgressPath(pathname: string): boolean {
  return /^\/exercises\/[^/]+\/progress$/.test(normalizePathname(pathname));
}

export function isTrainingPath(pathname: string): boolean {
  return matchesSegment(normalizePathname(pathname), "/training");
}

export function isRoutineExercisePickerPath(pathname: string): boolean {
  const normalized = normalizePathname(pathname);
  return (
    normalized === "/routines/new/exercises" ||
    /^\/routines\/[^/]+\/edit\/exercises$/.test(normalized)
  );
}

export function isHistoryDetailPath(pathname: string): boolean {
  return /^\/history\/[^/]+$/.test(normalizePathname(pathname));
}

export function isGlobalCoachConversationPath(pathname: string): boolean {
  const normalized = normalizePathname(pathname);
  return (
    /^\/coach\/c\/[^/]+$/.test(normalized) ||
    /^\/coach\/c\/[^/]+\/voice$/.test(normalized) ||
    /^\/coach\/c\/[^/]+\/proposals\/[^/]+$/.test(normalized) ||
    normalized === "/coach/voice" ||
    normalized === "/coach/history" ||
    normalized === "/coach/new"
  );
}

export function shouldShowBottomNav(pathname: string): boolean {
  return (
    !isTrainingPath(pathname) &&
    !isRoutineExercisePickerPath(pathname) &&
    !isHistoryDetailPath(pathname) &&
    !isGlobalCoachConversationPath(pathname)
  );
}

export function getActiveAppNavSection(pathname: string): AppNavSection | null {
  const normalized = normalizePathname(pathname);

  // Shared route tree: exercise progress belongs to Mi actividad, not Entrenar.
  if (isExerciseProgressPath(normalized)) {
    return "activity";
  }

  if (
    matchesSegment(normalized, "/routines") ||
    matchesSegment(normalized, "/exercises")
  ) {
    return "train";
  }

  if (
    normalized === "/" ||
    normalized === "/home" ||
    matchesSegment(normalized, "/coach")
  ) {
    return "coach";
  }

  if (
    matchesSegment(normalized, "/progress") ||
    matchesSegment(normalized, "/history")
  ) {
    return "activity";
  }

  // /profile, /training, and unknown paths do not highlight a primary tab.
  return null;
}
