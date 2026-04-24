<!--
  ChatDock — right-rail chat surface for the desktop shell
  (plan-008 Phase 4 / T8). Owns:
    - the active conversation id (lazy-created on first interaction)
    - loading messages via vue-query
    - the streaming turn (useChatStream) with live tool-call indicators
    - the desktop composer
  Keep this file lean — bubble paint lives in BubbleAgent/BubbleUser, the
  transport in useChatStream, and the composer in DesktopComposer.
-->
<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { useMutation, useQuery, useQueryClient } from '@tanstack/vue-query'

import BubbleAgent from '../composites/BubbleAgent.vue'
import BubbleUser from '../composites/BubbleUser.vue'
import DesktopComposer from '../composites/DesktopComposer.vue'
import StreamingCursor from '../primitives/StreamingCursor.vue'
import ToolCallIndicator from '../primitives/ToolCallIndicator.vue'
import MessageRole from '../primitives/MessageRole.vue'
import IconChevronDown from '../icons/IconChevronDown.vue'
import OneTapPrompts from './OneTapPrompts.vue'

import endpoints from '../../api/endpoints'
import type { Conversation, Message, ToolCall } from '../../api/types'
import { isUserMessageRole } from '../../composables/messageRole'
import { fetchDefaultChatConversationId } from '../../composables/resolveDefaultChat'
import { useChatMessagesJump } from '../../composables/useChatMessagesJump'
import { useChatStream } from '../../composables/useChatStream'

import './ChatDock.css'

const activeId = ref<string | null>(null)
const draft = ref('')
const queryClient = useQueryClient()
const stream = useChatStream()

const conversationQuery = useQuery<Conversation | null>({
  queryKey: computed(() => ['conversations', activeId.value]),
  queryFn: async () => {
    if (!activeId.value) return null
    return endpoints.conversations.get({ conversationId: activeId.value })
  },
  enabled: computed(() => activeId.value !== null),
})

const createMutation = useMutation({
  mutationFn: () => endpoints.conversations.create(),
  onSuccess: (c: Conversation) => {
    activeId.value = c.id
    void queryClient.invalidateQueries({ queryKey: ['conversations', c.id] })
  },
})

const messages = computed<Message[]>(() => conversationQuery.data.value?.messages ?? [])

const hasUserMessage = computed(() => messages.value.some((m) => isUserMessageRole(m.role)))

const streamingText = computed(() => stream.tokens.value.join(''))

const toolCalls = computed<ToolCall[]>(() => stream.toolCalls.value)

const {
  messagesEl,
  showJumpToBottom,
  onMessagesScroll,
  scrollToBottom,
  scheduleMeasure,
} = useChatMessagesJump()

watch(
  [messages, streamingText, toolCalls, () => stream.isStreaming.value],
  () => scheduleMeasure(),
  { deep: true },
)

watch(messagesEl, () => scheduleMeasure(), { flush: 'post' })

onMounted(() => {
  if (activeId.value) {
    return
  }
  void (async () => {
    try {
      const id = await fetchDefaultChatConversationId()
      if (id) {
        activeId.value = id
        void queryClient.invalidateQueries({ queryKey: ['conversations', id] })
      }
    } catch {
      // Keep empty; user can still start a new thread.
    }
  })()
})

async function ensureConversation(): Promise<string> {
  if (activeId.value) return activeId.value
  const created = await createMutation.mutateAsync()
  return created.id
}

async function startNewConversation(): Promise<void> {
  const created = await createMutation.mutateAsync()
  activeId.value = created.id
}

async function onSubmit(): Promise<void> {
  const text = draft.value.trim()
  if (!text || stream.isStreaming.value) return
  const convoId = await ensureConversation()
  draft.value = ''
  await stream.send(convoId, text)
  // Refetch the conversation so the persisted messages replace the
  // locally-accumulated stream state on next render.
  void queryClient.invalidateQueries({ queryKey: ['conversations', convoId] })
}

function onPick(text: string): void {
  draft.value = text
  void onSubmit()
}
</script>

<template>
  <div class="chat-dock">
    <header class="chat-dock-header">
      <span class="chat-dock-title">Chat</span>
      <button type="button" class="chat-dock-new-btn" @click="startNewConversation">
        New conversation
      </button>
    </header>

    <div class="chat-dock-messages-wrap">
      <div
        ref="messagesEl"
        class="chat-dock-messages thin-scroll"
        :class="{ 'chat-dock-messages--jump-pad': showJumpToBottom }"
        @scroll="onMessagesScroll"
      >
        <OneTapPrompts :has-user-message="hasUserMessage" @pick="onPick" />

        <template v-for="msg in messages" :key="msg.id">
          <BubbleUser v-if="isUserMessageRole(msg.role)">
            <MessageRole role="user" />
            {{ msg.content }}
          </BubbleUser>
          <BubbleAgent v-else>
            {{ msg.content }}
          </BubbleAgent>
        </template>

        <BubbleAgent v-if="stream.isStreaming.value || streamingText">
          <div v-if="toolCalls.length > 0" class="chat-dock-tool-calls">
            <ToolCallIndicator
              v-for="tc in toolCalls"
              :key="tc.id"
              :tool-name="tc.name"
              :status="
                tc.status === 'success' ? 'complete' : tc.status === 'error' ? 'error' : 'running'
              "
            />
          </div>
          {{ streamingText }}
          <StreamingCursor v-if="stream.isStreaming.value" />
        </BubbleAgent>
      </div>

      <button
        v-if="showJumpToBottom"
        type="button"
        class="chat-dock-jump-bottom"
        aria-label="Scroll to latest messages"
        @click="scrollToBottom"
      >
        <IconChevronDown :size="20" />
      </button>
    </div>

    <div class="chat-dock-composer">
      <DesktopComposer v-model="draft" @submit="onSubmit" />
    </div>
  </div>
</template>
