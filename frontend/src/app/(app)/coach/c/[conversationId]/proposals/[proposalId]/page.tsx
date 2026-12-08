import { GlobalCoachProposalReviewView } from "@/features/coach/global/components/proposals/global-coach-proposal-review-view";

export default async function GlobalCoachProposalReviewPage({
  params,
}: {
  params: Promise<{ conversationId: string; proposalId: string }>;
}) {
  const { conversationId, proposalId } = await params;

  return (
    <GlobalCoachProposalReviewView
      conversationId={conversationId}
      proposalId={proposalId}
    />
  );
}
