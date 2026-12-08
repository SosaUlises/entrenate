"use client";

import { Mic } from "lucide-react";
import Link from "next/link";
import { env } from "@/lib/env";

export type GlobalVoiceComposerLinkProps = {
  disabled?: boolean;
  href: string;
  label?: string;
};

/**
 * Compact 44x44px microphone entry point rendered inside ConversationComposer.trailingSlot
 * when the composer is empty and NEXT_PUBLIC_GLOBAL_COACH_VOICE_ENABLED is active.
 * Navigates to the immersive Global Voice screen without activating the microphone on click.
 */
export function GlobalVoiceComposerLink({
  disabled = false,
  href,
  label = "Hablar con Coach",
}: GlobalVoiceComposerLinkProps) {
  if (!env.globalCoachVoiceEnabled || disabled) {
    return null;
  }

  return (
    <Link
      aria-label={label}
      className="flex size-11 shrink-0 items-center justify-center rounded-full bg-surface-active text-text-primary transition-[background-color,color,transform] duration-[var(--motion-standard)] ease-[var(--ease-precise)] hover:bg-surface-interactive active:scale-[0.98] focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-focus motion-reduce:transition-none motion-reduce:active:scale-100"
      href={href}
      title={label}
    >
      <Mic aria-hidden="true" size={19} strokeWidth={2} />
    </Link>
  );
}
