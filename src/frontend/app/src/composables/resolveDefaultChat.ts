import type { ConversationSummary } from '../api/types'
import endpoints from '../api/endpoints'

function isChatSummary(s: ConversationSummary): boolean {
  const t = s.type
  if (t === 0) return true
  if (t === 1) return false
  if (t === 'Chat' || t === 'chat') return true
  if (t === 'WeeklyReview' || t === 'weeklyReview') return false
  return false
}

/**
 * Most recent chat thread with at least one message, or `null` if there is no history.
 */
export async function fetchDefaultChatConversationId(): Promise<string | null> {
  const items = await endpoints.conversations.list({ pageSize: 50 })
  const first = items.find((s) => s.messageCount > 0 && isChatSummary(s))
  return first?.id ?? null
}
