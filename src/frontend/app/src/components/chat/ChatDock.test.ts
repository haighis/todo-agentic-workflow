import { describe, expect, it, vi } from 'vitest'
import { mount, flushPromises } from '@vue/test-utils'
import { ref } from 'vue'
import { createPinia, setActivePinia } from 'pinia'

import ChatDock from './ChatDock.vue'
import type { Message, ToolCall } from '../../api/types'

// --- Fixture data returned by the mocked vue-query ---
const messages = ref<Message[]>([])
const isStreaming = ref(false)
const tokens = ref<string[]>([])
const toolCalls = ref<ToolCall[]>([])

// Spy we can assert against.
const sendSpy = vi.fn<(id: string, content: string) => Promise<void>>()

vi.mock('@tanstack/vue-query', () => ({
  useQuery: () => ({
    data: ref({ id: 'conv-1', messages: messages.value }),
    isLoading: ref(false),
  }),
  useMutation: (opts: { mutationFn: () => Promise<unknown> }) => ({
    mutate: vi.fn(),
    mutateAsync: vi.fn(async () => {
      const created = { id: 'conv-1' }
      opts.mutationFn?.()
      return created
    }),
  }),
  useQueryClient: () => ({ invalidateQueries: vi.fn() }),
}))

vi.mock('../../api/endpoints', () => ({
  default: {
    conversations: {
      create: vi.fn(async () => ({ id: 'conv-1' })),
      get: vi.fn(async () => ({ id: 'conv-1', messages: messages.value })),
    },
  },
}))

vi.mock('../../composables/useChatStream', () => ({
  useChatStream: () => ({
    isStreaming,
    tokens,
    toolCalls,
    error: ref(null),
    send: sendSpy,
    cancel: vi.fn(),
    reset: vi.fn(),
  }),
}))

function mountDock() {
  setActivePinia(createPinia())
  return mount(ChatDock)
}

describe('ChatDock.vue', () => {
  it('renders the header + new-conversation button', () => {
    messages.value = []
    isStreaming.value = false
    tokens.value = []
    toolCalls.value = []
    const wrapper = mountDock()
    expect(wrapper.find('.chat-dock-title').text()).toBe('Chat')
    expect(wrapper.find('.chat-dock-new-btn').text()).toContain('New conversation')
  })

  it('renders BubbleUser + BubbleAgent for persisted messages', () => {
    messages.value = [
      {
        id: 'm1',
        conversationId: 'conv-1',
        role: 'user',
        content: 'Hello',
        tokensIn: 0,
        tokensOut: 0,
        toolCallsJson: null,
        createdAt: '2024-01-01T00:00:00Z',
      },
      {
        id: 'm2',
        conversationId: 'conv-1',
        role: 'assistant',
        content: 'Hi there!',
        tokensIn: 0,
        tokensOut: 0,
        toolCallsJson: null,
        createdAt: '2024-01-01T00:00:01Z',
      },
    ]
    isStreaming.value = false
    tokens.value = []
    toolCalls.value = []
    const wrapper = mountDock()
    expect(wrapper.find('.bubble-user').text()).toContain('Hello')
    expect(wrapper.find('.bubble-agent').text()).toContain('Hi there!')
  })

  it('shows the streaming bubble + tool-call indicator + cursor while streaming', async () => {
    messages.value = []
    isStreaming.value = true
    tokens.value = ['Plann', 'ing ', 'your ', 'week']
    toolCalls.value = [{ id: 't1', name: 'list_todos', status: 'pending' }]
    const wrapper = mountDock()
    await flushPromises()

    const agent = wrapper.find('.bubble-agent')
    expect(agent.exists()).toBe(true)
    expect(agent.text()).toContain('Planning your week')
    expect(agent.find('.streaming-cursor').exists()).toBe(true)
    expect(agent.text()).toContain('Doing list_todos')

    // Flip the tool call to success and confirm the label flips.
    toolCalls.value = [{ id: 't1', name: 'list_todos', status: 'success' }]
    await flushPromises()
    expect(wrapper.find('.bubble-agent').text()).toContain('Did list_todos')
  })
})
