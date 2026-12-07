import { GlobalCoachHistoryView } from "@/features/coach/global/components/history/global-coach-history-view";

type CoachHistoryPageProps = {
  searchParams: Promise<{
    from?: string | string[];
    active?: string | string[];
  }>;
};

export default async function CoachHistoryPage({
  searchParams,
}: CoachHistoryPageProps) {
  const params = await searchParams;
  const from = Array.isArray(params.from) ? params.from[0] : params.from;
  const active = Array.isArray(params.active) ? params.active[0] : params.active;

  return (
    <GlobalCoachHistoryView
      activeConversationId={active ?? null}
      returnTo={from ?? null}
    />
  );
}
