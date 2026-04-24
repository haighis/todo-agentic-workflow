# Rotate the Agent Service Bearer Token

ADR-006 §Agent sidecar authentication gives the Violet API and the Python
agent sidecar a shared bearer secret so `/internal/*` endpoints can distinguish
sidecar calls from browser sessions. The token is symmetric: losing it means
either leaking a cross-user escalation path or locking the sidecar out. Rotate
it quarterly or immediately on any suspected exposure.

## TL;DR

1. Generate a new token (`scripts/rotate-agent-token.sh` or
   `scripts/rotate-agent-token.ps1`).
2. Put the new value in `AGENT_SERVICE_TOKEN_NEXT` on **both** the `api` and
   `agent` Deployments.
3. Roll pods. Let the overlap window settle (both tokens are accepted).
4. Promote `AGENT_SERVICE_TOKEN_NEXT` to `AGENT_SERVICE_TOKEN`, clear
   `AGENT_SERVICE_TOKEN_NEXT`.
5. Roll again.

## Why two slots

`AgentServiceOptions.TokenNext` is an optional alternate token accepted in
parallel with the primary `Token`. Without it, you would have to stop-the-world
across two containers to swap a single secret; the two-slot pattern lets each
pod pick up the new value on its own schedule.

## Step by step

### 1. Generate

```bash
./scripts/rotate-agent-token.sh
# …prints a 32-byte base64 token and instructions.
```

or on Windows

```powershell
.\scripts\rotate-agent-token.ps1
```

Store the value in your secrets manager. Never put it in git.

### 2. Stage the rotation

Update the relevant secret (k8s Secret / Terraform variable / Docker swarm
secret) so **both** the API and the agent pods receive

```
AGENT_SERVICE_TOKEN_NEXT=<new>
```

without changing `AGENT_SERVICE_TOKEN`.

### 3. Roll

- `kubectl rollout restart deployment/violet-api`
- `kubectl rollout restart deployment/violet-agent`

Wait for `kubectl rollout status` to report completed on both.

### 4. Promote

In your secrets store, move the value: set `AGENT_SERVICE_TOKEN=<new>` and
clear `AGENT_SERVICE_TOKEN_NEXT`.

### 5. Roll again

Same restart commands as step 3. After this pass, every pod is running on the
new primary with no alternate accepted.

## Monitoring the overlap window

During step 3 there is a brief window where one of the two sides is still
signing with the old token while the other accepts either. The API emits a
structured log entry (`SourceContext =
"Violet.Api.Auth.AgentServiceAuthenticationHandler"`) with
`@mt = "Bearer token is not recognised."` on rejection. If you observe this
log during the rotation, a pod has not picked up the new secret yet — re-check
the env vars.

Example Loki query:

```logql
{app="violet-api", Environment="prod"}
  |= "Bearer token is not recognised"
  | logfmt
```

Example CloudWatch / Azure Monitor KQL:

```kusto
AppLogs
| where AppName == "violet-api" and Message contains "Bearer token is not recognised"
| where TimeGenerated > ago(2h)
| summarize count() by bin(TimeGenerated, 1m)
```

Any non-trivial spike during the rotation = roll slower, verify secrets, and
re-promote only once the log line is quiet.

## Emergency revoke

If you suspect a token has leaked:

1. Generate a new token.
2. Set `AGENT_SERVICE_TOKEN=<new>` directly on both deployments (skip the
   staged `_NEXT` route — you want the old value unusable immediately).
3. Clear `AGENT_SERVICE_TOKEN_NEXT` so neither the compromised value nor any
   lingering copies are accepted.
4. Roll the pods.
5. File an incident ticket.

Cookie-auth sessions (browsers) are unaffected — they live on the Cookie
scheme, which is separate.
