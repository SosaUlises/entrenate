import { GlobalCoachConversationView } from "@/features/coach/global/components/global-coach-conversation-view";

export default async function GlobalCoachConversationPage({
  params,
}: {
  params: Promise<{ conversationId: string }>;
}) {
  const { conversationId } = await params;
  return <GlobalCoachConversationView conversationId={conversationId} />;
}
