export const env = {
  apiUrl: process.env.NEXT_PUBLIC_API_URL ?? "",
  globalCoachEnabled: process.env.NEXT_PUBLIC_GLOBAL_COACH_ENABLED === "true",
} as const;
