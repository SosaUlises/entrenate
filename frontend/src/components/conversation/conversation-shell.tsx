"use client";

import {
  useEffect,
  useRef,
  type ReactNode,
  type SyntheticEvent,
} from "react";
import { cn } from "@/lib/class-names";

export type ConversationShellProps = {
  /** Accessible label or title id for the conversation surface. */
  ariaLabel?: string;
  ariaLabelledBy?: string;
  children: ReactNode;
  className?: string;
  /** Stable bottom region (typically ConversationComposer). */
  composer?: ReactNode;
  /** Stable top region (typically ConversationHeader). */
  header?: ReactNode;
  /** Presentation mode: immersive full-viewport modal dialog or full-height page. */
  mode?: "modal" | "page";
  /** Called when the modal requests closure (Escape or backdrop/action). */
  onClose?: () => void;
  /** Controls visibility when mode="modal". */
  open?: boolean;
};

export function ConversationShell({
  ariaLabel,
  ariaLabelledBy,
  children,
  className,
  composer,
  header,
  mode = "modal",
  onClose,
  open = true,
}: ConversationShellProps) {
  const dialogRef = useRef<HTMLDialogElement>(null);
  const previousFocusRef = useRef<HTMLElement | null>(null);

  // Lock background scroll while immersive modal is open.
  useEffect(() => {
    if (mode !== "modal" || !open) return;

    const html = document.documentElement;
    const body = document.body;
    const previousHtmlOverflow = html.style.overflow;
    const previousBodyOverflow = body.style.overflow;

    html.style.overflow = "hidden";
    body.style.overflow = "hidden";

    return () => {
      html.style.overflow = previousHtmlOverflow;
      body.style.overflow = previousBodyOverflow;
    };
  }, [mode, open]);

  // Manage native modal dialog lifecycle and focus return to trigger.
  useEffect(() => {
    if (mode !== "modal") return;
    const dialog = dialogRef.current;
    if (!dialog) return;

    if (open) {
      if (!dialog.open) {
        previousFocusRef.current =
          document.activeElement instanceof HTMLElement
            ? document.activeElement
            : null;
        dialog.showModal();
      }
      return;
    }

    if (dialog.open) {
      dialog.close();
    }

    const returnTarget = previousFocusRef.current;
    previousFocusRef.current = null;
    if (returnTarget && returnTarget.isConnected) {
      returnTarget.focus();
    }
  }, [mode, open]);

  // Ensure focus and dialog state are restored on unmount.
  useEffect(() => {
    if (mode !== "modal") return;
    const dialog = dialogRef.current;
    return () => {
      if (dialog?.open) {
        dialog.close();
      }
      const returnTarget = previousFocusRef.current;
      previousFocusRef.current = null;
      if (returnTarget && returnTarget.isConnected) {
        returnTarget.focus();
      }
    };
  }, [mode]);

  function handleCancel(event: SyntheticEvent<HTMLDialogElement>) {
    event.preventDefault();
    onClose?.();
  }

  const content = (
    <div
      className={cn(
        "mx-auto flex h-full min-h-0 w-full max-w-[40rem] flex-col bg-background text-text-primary",
        className,
      )}
    >
      {header ? <div className="shrink-0">{header}</div> : null}
      <div className="flex min-h-0 flex-1 flex-col">{children}</div>
      {composer ? (
        <div className="shrink-0 border-t border-border/60 bg-background px-4 pt-3 pb-[max(0.75rem,env(safe-area-inset-bottom))] min-[360px]:px-5">
          {composer}
        </div>
      ) : null}
    </div>
  );

  if (mode === "page") {
    return (
      <div
        aria-label={ariaLabel}
        aria-labelledby={ariaLabelledBy}
        className="flex h-dvh w-full flex-col overflow-hidden bg-background"
      >
        {content}
      </div>
    );
  }

  return (
    <dialog
      aria-label={ariaLabel}
      aria-labelledby={ariaLabelledBy}
      aria-modal="true"
      className={cn(
        "fixed inset-0 m-0 h-dvh max-h-none w-screen max-w-none overflow-hidden border-0 bg-background p-0 text-text-primary backdrop:bg-background",
        "open:flex open:flex-col",
        "transition-opacity duration-[var(--motion-standard)] ease-[var(--ease-precise)] starting:opacity-0 motion-reduce:transition-none",
      )}
      onCancel={handleCancel}
      ref={dialogRef}
    >
      {open ? content : null}
    </dialog>
  );
}
