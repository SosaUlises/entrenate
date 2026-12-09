"use client";

import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import { ChartNoAxesCombined, Dumbbell, History, LogOut, UserRound } from "lucide-react";
import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useMemo,
  useRef,
  useState,
  type ReactNode,
} from "react";
import {
  APP_NAV_ITEMS,
  getActiveAppNavSection,
  isCoachHomePath,
  isGlobalCoachConversationPath,
  isHistoryDetailPath,
  isTrainingPath,
  shouldShowBottomNav,
  type AppNavSection,
} from "@/components/layout/app-navigation";
import { ActiveSessionBar } from "@/components/layout/active-session-bar";
import { BrandMark } from "@/components/layout/brand-mark";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { CoachEyes } from "@/components/ui/coach-eyes";
import { Spinner } from "@/components/ui/spinner";
import {
  getCurrentUserAction,
  type GetCurrentUserActionResult,
} from "@/features/auth/actions/get-current-user.action";
import { logoutAction } from "@/features/auth/actions/logout.action";
import { AuthenticatedUserProvider } from "@/features/auth/context/authenticated-user-context";
import type { CurrentUser } from "@/features/auth/types/auth.types";
import { clearAllComposerDrafts } from "@/features/coach/global/utils/global-coach-composer-draft";
import { clearAllInitialTurnHandoffs } from "@/features/coach/global/utils/global-coach-handoff-draft";
import { ActiveTrainingSessionProvider } from "@/features/training/context/active-training-session-context";
import { clearAllTrainingRestTimers } from "@/features/training/rest-timer-state";
import { useTrainingProfileGate } from "@/features/training-profile/gate/training-profile-gate";
import { cn } from "@/lib/class-names";
import { env } from "@/lib/env";

type UserState =
  | { status: "loading" }
  | { status: "error" }
  | { status: "ready"; user: CurrentUser };

type AppShellBottomSlotContextValue = {
  setBottomSlot: (node: ReactNode | null) => void;
};

const AppShellBottomSlotContext = createContext<AppShellBottomSlotContextValue | null>(
  null,
);

/**
 * Mounts an optional Coach-only bottom region directly above AppShell's
 * integrated navigation bar without prop-drilling through App Router layouts.
 */
export function AppShellBottomSlot({ children }: { children: ReactNode }) {
  const ctx = useContext(AppShellBottomSlotContext);

  useEffect(() => {
    if (!ctx) return;
    ctx.setBottomSlot(children);
    return () => ctx.setBottomSlot(null);
  }, [children, ctx]);

  return null;
}

export type AppShellProps = {
  /** Optional Coach-only bottom region mounted directly above the integrated navigation bar. */
  bottomSlot?: ReactNode;
  children: ReactNode;
};

export function AppShell({ bottomSlot, children }: AppShellProps) {
  const pathname = usePathname();
  const router = useRouter();
  const isCoachHome = isCoachHomePath(pathname);
  const isTrainingPage = isTrainingPath(pathname);
  const isHistoryDetailPage = isHistoryDetailPath(pathname);
  const isGlobalConversationPage = isGlobalCoachConversationPath(pathname);
  const activeSection = getActiveAppNavSection(pathname);
  const showBottomNav = shouldShowBottomNav(pathname);
  const { invalidateSession } = useTrainingProfileGate();
  const [userState, setUserState] = useState<UserState>({ status: "loading" });
  const [isSigningOut, setIsSigningOut] = useState(false);
  const [signOutFailed, setSignOutFailed] = useState(false);
  const [dynamicBottomSlot, setDynamicBottomSlot] = useState<ReactNode | null>(null);
  const [bottomChromeHeight, setBottomChromeHeight] = useState<number | null>(null);
  const bottomChromeRef = useRef<HTMLDivElement>(null);
  const bottomSlotContextValue = useMemo(
    () => ({ setBottomSlot: setDynamicBottomSlot }),
    [],
  );

  const effectiveBottomSlot = isGlobalConversationPage
    ? null
    : (bottomSlot ?? dynamicBottomSlot);
  const hasBottomSlot = Boolean(effectiveBottomSlot);
  const hasBottomChrome = hasBottomSlot || showBottomNav;

  useEffect(() => {
    if (
      userState.status !== "ready" ||
      isGlobalConversationPage ||
      !hasBottomChrome ||
      typeof ResizeObserver === "undefined"
    ) {
      return;
    }

    const node = bottomChromeRef.current;
    if (!node) return;

    const updateHeight = () => {
      const next = Math.ceil(node.getBoundingClientRect().height);
      if (next > 0) {
        setBottomChromeHeight(next);
      }
    };

    updateHeight();
    const observer = new ResizeObserver(updateHeight);
    observer.observe(node);

    return () => {
      observer.disconnect();
    };
  }, [hasBottomChrome, hasBottomSlot, isGlobalConversationPage, showBottomNav, userState.status]);

  const handleUserResult = useCallback((result: GetCurrentUserActionResult) => {
    if (result.status === "unauthenticated") {
      invalidateSession();
      router.replace("/login");
      return;
    }

    setUserState(
      result.status === "ready"
        ? { status: "ready", user: result.user }
        : { status: "error" },
    );
  }, [invalidateSession, router]);

  useEffect(() => {
    let isActive = true;

    void getCurrentUserAction().then(
      (result) => {
        if (isActive) {
          handleUserResult(result);
        }
      },
      () => {
        if (isActive) {
          setUserState({ status: "error" });
        }
      },
    );

    return () => {
      isActive = false;
    };
  }, [handleUserResult]);

  const handleLogout = async () => {
    if (isSigningOut) {
      return;
    }

    setIsSigningOut(true);
    setSignOutFailed(false);

    try {
      clearAllInitialTurnHandoffs();
      clearAllComposerDrafts();
      clearAllTrainingRestTimers();
      await logoutAction();
      invalidateSession();
      router.replace("/login");
    } catch {
      setSignOutFailed(true);
      setIsSigningOut(false);
    }
  };

  if (userState.status === "loading") {
    return (
      <div className="grid min-h-dvh place-items-center bg-background" role="status">
        <Spinner className="size-6 text-primary" label="Cargando inicio" />
      </div>
    );
  }

  if (userState.status === "error") {
    return (
      <main className="mx-auto flex min-h-dvh w-full max-w-md flex-col items-center justify-center gap-5 bg-background px-5 text-center">
        <Alert title="No pudimos cargar tu cuenta." variant="error">
          Revisá tu conexión e intentá nuevamente.
        </Alert>
        <div className="flex gap-3">
          <Button
            onClick={() => {
              setUserState({ status: "loading" });
              void getCurrentUserAction().then(handleUserResult, () => {
                setUserState({ status: "error" });
              });
            }}
            variant="secondary"
          >
            Reintentar
          </Button>
          <Button disabled={isSigningOut} onClick={() => void handleLogout()} variant="ghost">
            Cerrar sesión
          </Button>
        </div>
        {signOutFailed ? (
          <Alert variant="error">No pudimos cerrar sesión.</Alert>
        ) : null}
      </main>
    );
  }

  const nombre = userState.user.nombre.trim();
  const initial = nombre.charAt(0).toLocaleUpperCase("es-AR") || "?";

  if (isGlobalConversationPage) {
    return (
      <AuthenticatedUserProvider key={userState.user.userId} user={userState.user}>
        <ActiveTrainingSessionProvider userId={userState.user.userId}>
          <div className="min-h-dvh w-full bg-background">{children}</div>
        </ActiveTrainingSessionProvider>
      </AuthenticatedUserProvider>
    );
  }

  return (
    <AuthenticatedUserProvider key={userState.user.userId} user={userState.user}>
      <ActiveTrainingSessionProvider userId={userState.user.userId}>
        <AppShellBottomSlotContext.Provider value={bottomSlotContextValue}>
        <div className={cn("min-h-dvh w-full bg-background", isTrainingPage && "overflow-x-clip")}>
          <div
            className={cn(
              "mx-auto min-w-0 w-full",
              isCoachHome
                ? "max-w-[40rem] px-4 min-[360px]:px-5"
                : "max-w-2xl px-4 sm:px-12",
            )}
          >
            {isCoachHome ? (
              <header className="flex items-center justify-between gap-4 pt-[max(0.875rem,env(safe-area-inset-top))] sm:pt-5">
                <Link
                  aria-label="Entrenate, ir al Coach"
                  className="-ml-2.5 inline-flex min-h-11 items-center rounded-control-sm focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus"
                  href="/home"
                >
                  <BrandMark size="header" />
                </Link>

                <div className="flex items-center gap-1.5">
                  {env.globalCoachEnabled ? (
                    <Link
                      aria-label="Conversaciones anteriores"
                      className="flex size-11 items-center justify-center rounded-full text-text-secondary transition-colors duration-[var(--motion-standard)] ease-[var(--ease-precise)] hover:bg-surface-interactive hover:text-text-primary focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus motion-reduce:transition-none"
                      href="/coach/history?from=%2Fhome"
                    >
                      <History aria-hidden="true" size={20} strokeWidth={2} />
                    </Link>
                  ) : null}

                  <AccountMenu
                    initial={initial}
                    isSigningOut={isSigningOut}
                    onLogout={handleLogout}
                  />
                </div>
              </header>
            ) : null}

            {signOutFailed ? (
              <div className="mt-5">
                <Alert variant="error">No pudimos cerrar sesión. Intentá nuevamente.</Alert>
              </div>
            ) : null}

            <main
              className={cn(
                "mx-auto min-w-0 w-full max-w-full",
                isTrainingPage || isHistoryDetailPage
                  ? "pb-[calc(2rem+env(safe-area-inset-bottom))]"
                  : hasBottomSlot && showBottomNav
                    ? "pb-[calc(10rem+env(safe-area-inset-bottom))]"
                    : "pb-[calc(5.5rem+env(safe-area-inset-bottom))]",
                isCoachHome
                  ? hasBottomSlot
                    ? "pt-2 sm:pt-4"
                    : "pt-5 sm:pt-7"
                  : "pt-5 sm:pt-8",
              )}
              style={
                hasBottomChrome &&
                !isTrainingPage &&
                !isHistoryDetailPage &&
                bottomChromeHeight !== null
                  ? { paddingBottom: `${bottomChromeHeight + 16}px` }
                  : undefined
              }
            >
              {children}
            </main>
          </div>

          {hasBottomChrome ? (
            <div
              className="fixed inset-x-0 bottom-0 z-10 bg-background"
              ref={bottomChromeRef}
            >
              {showBottomNav && !isCoachHome ? <ActiveSessionBar /> : null}

              {effectiveBottomSlot ? (
                <div className="border-t border-border/60 bg-background">
                  <div className="mx-auto w-full max-w-[40rem] px-4 py-2 min-[360px]:px-5">
                    {effectiveBottomSlot}
                  </div>
                </div>
              ) : null}

              {showBottomNav ? (
                <nav
                  aria-label="Navegación principal"
                  className="border-t border-border bg-background pb-[env(safe-area-inset-bottom)]"
                >
                  <div className="mx-auto grid w-full max-w-[37.5rem] grid-cols-3">
                    {APP_NAV_ITEMS.map((item) => {
                      const isActive = activeSection === item.id;

                      return (
                        <Link
                          aria-current={isActive ? "page" : undefined}
                          className={cn(
                            "group relative flex min-h-[3.75rem] min-w-0 flex-col items-center justify-center gap-1 px-2 pt-2 pb-2.5 text-[0.8125rem] font-semibold leading-4 transition-colors duration-[var(--motion-standard)] ease-[var(--ease-precise)] focus-visible:outline-2 focus-visible:outline-offset-[-2px] focus-visible:outline-focus motion-reduce:transition-none",
                            isActive
                              ? "text-text-primary"
                              : "text-text-muted hover:text-text-primary",
                          )}
                          href={item.href}
                          key={item.id}
                        >
                          <span
                            aria-hidden="true"
                            className="flex h-6 w-10 items-center justify-center"
                          >
                            <NavItemIcon section={item.id} />
                          </span>
                          <span className="max-w-full truncate whitespace-nowrap">
                            {item.label}
                          </span>
                          {isActive ? (
                            <span
                              aria-hidden="true"
                              className="pointer-events-none absolute bottom-1 left-1/2 h-0.5 w-5 -translate-x-1/2 rounded-full bg-thermal-accent"
                            />
                          ) : null}
                        </Link>
                      );
                    })}
                  </div>
                </nav>
              ) : null}
            </div>
          ) : null}
        </div>
      </AppShellBottomSlotContext.Provider>
      </ActiveTrainingSessionProvider>
    </AuthenticatedUserProvider>
  );
}

function NavItemIcon({ section }: { section: AppNavSection }) {
  if (section === "train") {
    return <Dumbbell aria-hidden="true" size={22} strokeWidth={1.9} />;
  }

  if (section === "coach") {
    return (
      <CoachEyes
        ambientMotion={false}
        className="[&_path]:fill-current"
        expression="neutral"
        operationalState="available"
        size={30}
      />
    );
  }

  return <ChartNoAxesCombined aria-hidden="true" size={22} strokeWidth={1.9} />;
}

function AccountMenu({
  initial,
  isSigningOut,
  onLogout,
}: {
  initial: string;
  isSigningOut: boolean;
  onLogout: () => Promise<void>;
}) {
  const detailsRef = useRef<HTMLDetailsElement>(null);

  const closeMenu = () => {
    if (detailsRef.current) {
      detailsRef.current.open = false;
    }
  };

  return (
    <details
      className="group relative shrink-0"
      onKeyDown={(event) => {
        if (event.key === "Escape") {
          closeMenu();
        }
      }}
      ref={detailsRef}
    >
      <summary
        aria-label="Abrir menú de cuenta"
        className="flex size-11 cursor-pointer list-none items-center justify-center rounded-full border border-border-strong bg-surface-interactive font-brand text-base font-bold text-text-primary transition-colors duration-[var(--motion-standard)] ease-[var(--ease-precise)] marker:hidden hover:bg-surface-active focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus motion-reduce:transition-none [&::-webkit-details-marker]:hidden"
      >
        {initial}
      </summary>
      <div className="absolute right-0 z-20 mt-2 w-48 rounded-card border border-border bg-surface-elevated p-1 shadow-elevated">
        <Link
          className="flex min-h-11 w-full items-center gap-3 rounded-control-sm px-3 text-left text-sm font-medium text-text-primary transition-colors duration-[var(--motion-fast)] hover:bg-surface-active focus-visible:outline-2 focus-visible:outline-focus motion-reduce:transition-none"
          href="/profile"
          onClick={closeMenu}
        >
          <UserRound aria-hidden="true" size={18} />
          Perfil
        </Link>
        <button
          className="flex min-h-11 w-full items-center gap-3 rounded-control-sm px-3 text-left text-sm font-medium text-text-primary transition-colors duration-[var(--motion-fast)] hover:bg-surface-active focus-visible:outline-2 focus-visible:outline-focus motion-reduce:transition-none"
          disabled={isSigningOut}
          onClick={() => void onLogout()}
          type="button"
        >
          <LogOut aria-hidden="true" size={18} />
          {isSigningOut ? "Saliendo..." : "Cerrar sesión"}
        </button>
      </div>
    </details>
  );
}
