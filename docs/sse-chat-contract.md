# SSE Chat Wire Contract

**Owner:** Plan-007 T28. Single source of truth for the `POST /api/v1/conversations/{id}/messages` SSE response format. The agent sidecar (plan-001) implements the producer side; the SPA (plan-008) implements the consumer side.

**Transport:** `text/event-stream` over HTTP/1.1. UTF-8 encoded. Framing per [WHATWG event-stream spec](https://html.spec.whatwg.org/multipage/server-sent-events.html): each event is delimited by a blank line, and each line inside the event carries a single field (`event:`, `data:`, `id:`, or `retry:`).

## Event grammar

```
stream   := ( token | tool_call | tool_result | heartbeat )* ( done | error )
```

Exactly one terminal event (`done` or `error`) is emitted; the stream closes immediately after. A well-formed stream never emits both.

| Event         | When                                                           | `data` shape                                   |
|---------------|----------------------------------------------------------------|------------------------------------------------|
| `token`       | Incremental assistant text chunk                               | `{ "delta": string }`                          |
| `tool_call`   | Agent invoked a tool (shown to user as a "doing X" affordance) | `{ "id": string, "name": string, "arguments": object }` |
| `tool_result` | Tool returned                                                  | `{ "id": string, "name": string, "ok": boolean, "summary": string }` — `name` is the tool id (e.g. `create_todo`); the SPA may use it to refetch related data. |
| `heartbeat`   | Long silence — proxy-buffering defense                         | `{}` (empty object, or `retry:` field only)    |
| `done`        | Stream complete                                                | `{ "messageId": string (UUID) }`               |
| `error`       | Fatal error; stream closes                                     | `{ "code": string, "title": string }`          |

## Cadence

- **Heartbeat**: producers MUST emit a `heartbeat` event within 15 seconds of the previous event (or of stream open). Consumers MAY treat a 20-second silence as a protocol error and disconnect.
- **Token**: emitted as the LLM streams them; no cadence guarantee other than the heartbeat floor.
- **Done / Error**: always the last event. The producer closes the connection immediately after.

## Cancellation

If the client disconnects mid-stream, the producer MUST:
1. Cancel the outstanding LLM call (token cost containment).
2. Persist the partial assistant message with `Status = Truncated` via `POST /internal/messages`.
3. Release any per-turn resources (tool subprocesses, locks).

## Examples

### Happy path

```
event: token
data: {"delta":"Here is"}

event: token
data: {"delta":" your summary."}

event: done
data: {"messageId":"018fabcd-1234-7abc-9def-1234567890ab"}

```

### Tool call mid-stream

```
event: token
data: {"delta":"Let me check"}

event: tool_call
data: {"id":"tc-1","name":"lookupTodo","arguments":{"id":"018fabcd-1111-7abc-..."}}

event: tool_result
data: {"id":"tc-1","name":"list_todos","ok":true,"summary":"Found 3 matching todos"}

event: token
data: {"delta":" — you have three active todos."}

event: done
data: {"messageId":"018fabcd-2222-7abc-..."}

```

### Error termination

```
event: error
data: {"code":"upstream_unavailable","title":"LLM provider returned 503"}

```

## Schemas

Machine-readable schemas live next to this document:

- [`schemas/sse-events/token.schema.json`](schemas/sse-events/token.schema.json)
- [`schemas/sse-events/tool_call.schema.json`](schemas/sse-events/tool_call.schema.json)
- [`schemas/sse-events/tool_result.schema.json`](schemas/sse-events/tool_result.schema.json)
- [`schemas/sse-events/heartbeat.schema.json`](schemas/sse-events/heartbeat.schema.json)
- [`schemas/sse-events/done.schema.json`](schemas/sse-events/done.schema.json)
- [`schemas/sse-events/error.schema.json`](schemas/sse-events/error.schema.json)

## Consumer expectations

Plan-001's pytest contract test and the Plan-007 `SseChatContractTests` fixture both drive a conforming producer and assert:

- Content-Type is `text/event-stream`.
- The event order satisfies the grammar above.
- A `heartbeat` appears within 15 seconds when no other event fires.
- Disposing the client mid-stream terminates the producer cleanly (no lingering connections).

## Changing this contract

Any change to the event set, field names, or cadence requires amending ADR-007 and re-publishing both the spec and the contract fixture. Additive changes (new optional field, new optional event type) can ship in the current ADR revision if and only if existing consumers continue to validate.
