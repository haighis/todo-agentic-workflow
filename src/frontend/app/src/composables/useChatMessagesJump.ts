import { nextTick, onMounted, ref, type Ref } from 'vue'

/**
 * Scrollable chat message column: show a “jump to bottom” control when the
 * user has scrolled up, and smooth-scroll to the latest messages on demand.
 */
export function useChatMessagesJump(thresholdPx = 72) {
  const messagesEl: Ref<HTMLElement | null> = ref(null)
  const showJumpToBottom = ref(false)

  function updateJumpVisibility() {
    const el = messagesEl.value
    if (!el) {
      showJumpToBottom.value = false
      return
    }
    const distanceFromBottom = el.scrollHeight - el.scrollTop - el.clientHeight
    showJumpToBottom.value = distanceFromBottom > thresholdPx
  }

  function scrollToBottom() {
    const el = messagesEl.value
    if (!el) return
    el.scrollTo({ top: el.scrollHeight, behavior: 'smooth' })
    requestAnimationFrame(() => updateJumpVisibility())
  }

  function scheduleMeasure() {
    void nextTick(() => updateJumpVisibility())
  }

  onMounted(() => {
    scheduleMeasure()
  })

  return {
    messagesEl,
    showJumpToBottom,
    onMessagesScroll: updateJumpVisibility,
    scrollToBottom,
    scheduleMeasure,
  }
}
