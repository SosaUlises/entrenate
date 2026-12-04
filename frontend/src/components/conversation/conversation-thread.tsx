"use client";

import { ArrowDown, Loader2 } from "lucide-react";
import {
  useCallback,
  useEffect,
  useLayoutEffect,
  useRef,
  useState,
  type ReactNode,
} from "react";
import { cn } from "@/lib/class-names";

const BOTTOM_THRESHOLD_PX = 96;
const JUMP_BUTTON_THRESHOLD_PX = 180;

export type ConversationThreadProps = {
  /** Change trigger (e.g. turn count or processing state) that auto-scrolls when user is at bottom. */
  autoScrollKey?: string | number;
  /** Optional pagination support for loading older turns without breaking existing consumers. */
  hasOlderMessages?: boolean;
  isLoadingOlder?: boolean;
  onLoadOlder?: () => void;
  loadOlderLabel?: string;
  children: ReactNode;
  className?: string;
};

export function ConversationThread({
  autoScrollKey,
  hasOlderMessages = false,
  isLoadingOlder = false,
  onLoadOlder,
  loadOlderLabel = "Cargar mensajes anteriores",
  children,
  className,
}: ConversationThreadProps) {
  const scrollContainerRef = useRef<HTMLDivElement>(null);
  const isNearBottomRef = useRef(true);
  const previousScrollHeightRef = useRef<number | null>(null);
  const [showJumpToBottom, setShowJumpToBottom] = useState(false);

  const checkNearBottom = useCallback(() => {
    const el = scrollContainerRef.current;
    if (!el) return true;
    const distanceFromBottom = el.scrollHeight - el.scrollTop - el.clientHeight;
    return distanceFromBottom <= BOTTOM_THRESHOLD_PX;
  }, []);

  const checkFarFromBottom = useCallback(() => {
    const el = scrollContainerRef.current;
    if (!el) return false;
    const distanceFromBottom = el.scrollHeight - el.scrollTop - el.clientHeight;
    return distanceFromBottom > JUMP_BUTTON_THRESHOLD_PX;
  }, []);

  const scrollToBottom = useCallback((behavior: ScrollBehavior = "smooth") => {
    const el = scrollContainerRef.current;
    if (!el) return;
    const prefersReduced =
      typeof window !== "undefined" &&
      window.matchMedia?.("(prefers-reduced-motion: reduce)").matches;
    el.scrollTo({
      behavior: prefersReduced ? "auto" : behavior,
      top: el.scrollHeight,
    });
    isNearBottomRef.current = true;
    setShowJumpToBottom(false);
  }, []);

  function handleScroll() {
    const nearBottom = checkNearBottom();
    isNearBottomRef.current = nearBottom;
    if (nearBottom) {
      setShowJumpToBottom(false);
    }
  }

  function handleLoadOlderClick() {
    if (!onLoadOlder || isLoadingOlder) return;
    const el = scrollContainerRef.current;
    if (el) {
      previousScrollHeightRef.current = el.scrollHeight;
    }
    onLoadOlder();
  }

  useLayoutEffect(() => {
    const prevHeight = previousScrollHeightRef.current;
    const el = scrollContainerRef.current;
    if (prevHeight === null || !el || isLoadingOlder) return;

    const delta = el.scrollHeight - prevHeight;
    if (delta > 0) {
      el.scrollTop += delta;
    }
    previousScrollHeightRef.current = null;
  }, [children, isLoadingOlder]);

  useEffect(() => {
    if (autoScrollKey === undefined) return;
    if (previousScrollHeightRef.current !== null) return;

    const frame = window.requestAnimationFrame(() => {
      if (isNearBottomRef.current) {
        scrollToBottom("smooth");
      } else if (checkFarFromBottom()) {
        setShowJumpToBottom(true);
      }
    });

    return () => window.cancelAnimationFrame(frame);
  }, [autoScrollKey, checkFarFromBottom, scrollToBottom]);

  return (
    <div className="relative flex min-h-0 flex-1 flex-col">
      <div
        aria-live="polite"
        aria-relevant="additions"
        className={cn(
          "coach-scrollbar min-h-0 flex-1 overflow-y-auto overscroll-contain px-4 pt-4 pb-8 min-[360px]:px-5 sm:pt-5",
          className,
        )}
        onScroll={handleScroll}
        ref={scrollContainerRef}
      >
        <div className="flex flex-col gap-5">
          {hasOlderMessages && onLoadOlder ? (
            <div className="flex justify-center">
              <button
                className="inline-flex min-h-11 items-center gap-2 rounded-full border border-border-default bg-surface-subtle px-4 text-[0.8125rem] font-medium text-text-secondary transition-colors duration-[var(--motion-standard)] ease-[var(--ease-precise)] hover:border-border-strong hover:text-text-primary focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus disabled:cursor-not-allowed disabled:opacity-60 motion-reduce:transition-none"
                disabled={isLoadingOlder}
                onClick={handleLoadOlderClick}
                type="button"
              >
                {isLoadingOlder ? (
                  <>
                    <Loader2 aria-hidden="true" className="animate-spin" size={14} />
                    Cargando anteriores...
                  </>
                ) : (
                  loadOlderLabel
                )}
              </button>
            </div>
          ) : null}
          {children}
        </div>
      </div>

      {showJumpToBottom ? (
        <div className="pointer-events-none absolute right-4 bottom-2.5 flex justify-end">
          <button
            className="pointer-events-auto inline-flex min-h-11 items-center gap-1.5 rounded-full border border-border-strong bg-surface-elevated/95 px-3.5 text-[0.8125rem] font-semibold text-text-primary shadow-elevated transition-colors duration-[var(--motion-standard)] ease-[var(--ease-precise)] hover:bg-surface-active focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus motion-reduce:transition-none"
            onClick={() => scrollToBottom("smooth")}
            type="button"
          >
            <ArrowDown aria-hidden="true" size={14} strokeWidth={2.2} />
            Ir al último mensaje
          </button>
        </div>
      ) : null}
    </div>
  );
}
