# Agentic harness

## Sprint 4: inline turn loop

For Sprint 4 the agent sidecar ships an **in-repo, self-authored turn loop**
under [`app/harness/`](app/harness/__init__.py) rather than vendoring an
upstream third-party project. The plan-001 ADR allows for either approach
provided the harness is small, readable, and substitutable; the inline loop
is well under 200 lines, has zero external runtime dependencies beyond
`httpx`, and is licensed under the same Apache-2.0 terms as the rest of
the repository.

### What the loop does

The `TurnLoop` class:

1. Accepts a system prompt, message history, tool schemas, and a model id.
2. Calls OpenRouter's OpenAI-compatible Chat Completions endpoint with
   `stream=true`.
3. Parses the SSE response into discriminated `TurnEvent` values
   (`TokenDelta`, `ToolCallRequest`, `Done`, `Error`).
4. Suspends after a `ToolCallRequest`, awaits the caller's
   `ToolCallResult`, appends both to the running message list, and
   re-issues a streaming request.
5. Terminates on `finish_reason=stop`, on the per-turn tool-call limit,
   or on caller cancellation (an `asyncio.CancelledError` propagates
   cleanly).

### Substituting an external harness later

The loop deliberately exposes a tiny surface (`TurnLoop.run(...)` returns
an `AsyncIterator[TurnEvent]`). Replacing it with a vendored upstream
project amounts to:

1. Adding the upstream tarball or git subtree under
   `src/agent/vendor/harness/`.
2. Re-implementing `TurnLoop.run` as an adapter over the upstream's
   turn loop primitive.
3. Updating this document with the upstream commit SHA, license, and
   bump procedure.

No call site outside `app/harness/` needs to change.

### Why not vendor right now

No upstream project has been chosen for Sprint 4. The shape of our tool
catalogue, prompt-caching strategy, and SSE wire contract is stable
enough that wiring the inline loop first lets us prove the round trip
end-to-end and migrate to a vendored harness on a later sprint without
disturbing the rest of the codebase.
