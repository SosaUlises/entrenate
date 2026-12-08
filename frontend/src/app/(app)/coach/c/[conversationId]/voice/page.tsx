import { GlobalVoiceView } from "@/features/coach/global/voice/components/global-voice-view";

export default async function GlobalConversationVoicePage({
  params,
}: {
  params: Promise<{ conversationId: string }>;
}) {
  const { conversationId } = await params;
  return <GlobalVoiceView conversationId={conversationId} />;
}
