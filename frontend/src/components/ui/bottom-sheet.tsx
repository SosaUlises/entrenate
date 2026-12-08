"use client";

import { X } from "lucide-react";
import {
  useEffect,
  useId,
  useRef,
  type MouseEvent,
  type ReactNode,
  type SyntheticEvent,
} from "react";
import { cn } from "@/lib/class-names";

type BottomSheetProps = {
  children: ReactNode;
  className?: string;
  closeLabel?: string;
  description?: string;
  dismissible?: boolean;
  footer?: ReactNode;
  onClose: () => void;
  open: boolean;
  title: string;
};

export function BottomSheet({
  children,
  className,
  closeLabel = "Cerrar",
  description,
  dismissible = true,
  footer,
  onClose,
  open,
  title,
}: BottomSheetProps) {
  const dialogRef = useRef<HTMLDialogElement>(null);
  const closeButtonRef = useRef<HTMLButtonElement>(null);
  const previousFocusRef = useRef<HTMLElement | null>(null);
  const titleId = useId();
  const descriptionId = useId();

  useEffect(() => {
    if (!open) return;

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
  }, [open]);

  useEffect(() => {
    const dialog = dialogRef.current;
    if (!dialog) return;

    if (open) {
      if (!dialog.open) {
        previousFocusRef.current =
          document.activeElement instanceof HTMLElement
            ? document.activeElement
            : null;
        dialog.showModal();
        const frame = window.requestAnimationFrame(() => {
          if (closeButtonRef.current) {
            closeButtonRef.current.focus();
          } else {
            dialog.focus();
          }
        });
        return () => window.cancelAnimationFrame(frame);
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
  }, [open]);

  useEffect(() => {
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
  }, []);

  function handleCancel(event: SyntheticEvent<HTMLDialogElement>) {
    event.preventDefault();
    if (dismissible) {
      onClose();
    }
  }

  function handleBackdropClick(event: MouseEvent<HTMLDialogElement>) {
    if (!dismissible) return;
    const bounds = event.currentTarget.getBoundingClientRect();
    const outside =
      event.clientX < bounds.left ||
      event.clientX > bounds.right ||
      event.clientY < bounds.top ||
      event.clientY > bounds.bottom;
    if (outside) {
      onClose();
    }
  }

  return (
    <dialog
      aria-describedby={description ? descriptionId : undefined}
      aria-labelledby={titleId}
      className={cn(
        "fixed inset-x-0 bottom-0 top-auto m-0 max-h-[min(88dvh,42rem)] w-full max-w-none overflow-hidden rounded-t-overlay border border-b-0 border-border bg-surface-elevated p-0 text-text-primary shadow-elevated backdrop:bg-background/75 open:flex open:flex-col sm:inset-0 sm:m-auto sm:max-h-[min(86dvh,40rem)] sm:max-w-lg sm:rounded-overlay sm:border-b",
        "transition-[opacity,transform] duration-[var(--motion-transition)] ease-[var(--ease-precise)] starting:translate-y-4 starting:opacity-0 motion-reduce:transition-none motion-reduce:starting:translate-y-0",
        className,
      )}
      onCancel={handleCancel}
      onClick={handleBackdropClick}
      ref={dialogRef}
      tabIndex={-1}
    >
      <div className="flex shrink-0 flex-col border-b border-border px-5 pt-3 pb-4">
        <span
          aria-hidden="true"
          className="mx-auto mb-3 h-1 w-10 rounded-full bg-border-strong sm:hidden"
        />
        <div className="flex items-start justify-between gap-4">
          <div className="min-w-0">
            <h2
              className="font-brand text-[1.375rem] font-semibold leading-[1.3] text-text-primary"
              id={titleId}
            >
              {title}
            </h2>
            {description ? (
              <p
                className="mt-1 text-sm leading-5 text-text-secondary"
                id={descriptionId}
              >
                {description}
              </p>
            ) : null}
          </div>

          {dismissible ? (
            <button
              aria-label={closeLabel}
              className="flex size-11 shrink-0 items-center justify-center rounded-control-sm text-text-secondary transition-colors duration-[var(--motion-standard)] ease-[var(--ease-precise)] hover:bg-surface-active hover:text-text-primary focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus motion-reduce:transition-none"
              onClick={onClose}
              ref={closeButtonRef}
              type="button"
            >
              <X aria-hidden="true" size={20} strokeWidth={2} />
            </button>
          ) : null}
        </div>
      </div>

      <div
        className={cn(
          "min-h-0 flex-1 overflow-y-auto overscroll-contain px-5 py-5",
          !footer && "pb-[max(1.5rem,env(safe-area-inset-bottom))]",
        )}
      >
        {children}
      </div>

      {footer ? (
        <div className="shrink-0 border-t border-border bg-surface-elevated px-5 pt-4 pb-[max(1rem,env(safe-area-inset-bottom))]">
          {footer}
        </div>
      ) : null}
    </dialog>
  );
}
