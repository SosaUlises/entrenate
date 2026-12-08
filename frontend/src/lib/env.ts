const globalCoachEnabled = process.env.NEXT_PUBLIC_GLOBAL_COACH_ENABLED === "true";

export const env = {
  apiUrl: process.env.NEXT_PUBLIC_API_URL ?? "",
  globalCoachEnabled,
  globalCoachVoiceEnabled:
    globalCoachEnabled && process.env.NEXT_PUBLIC_GLOBAL_COACH_VOICE_ENABLED === "true",
} as const;
