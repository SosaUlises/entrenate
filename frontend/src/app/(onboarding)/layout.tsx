import type { ReactNode } from "react";
import { getCurrentUser } from "@/features/auth/services/auth.service";
import { getAuthToken } from "@/features/auth/services/session.service";
import { OnboardingShell } from "@/components/layout/onboarding-shell";
import { TrainingProfileGate } from "@/features/training-profile/gate/training-profile-gate";
import { OnboardingProvider } from "@/features/training-profile/onboarding/context/onboarding-context";

export default async function OnboardingLayout({ children }: { children: ReactNode }) {
  const token = await getAuthToken();
  const user = token ? await getCurrentUser(token).catch(() => undefined) : undefined;
  const ownerId = user?.userId;

  return (
    <OnboardingShell>
      <TrainingProfileGate access="onboarding">
        <OnboardingProvider key={ownerId} ownerId={ownerId}>{children}</OnboardingProvider>
      </TrainingProfileGate>
    </OnboardingShell>
  );
}
