# rotate-agent-token.ps1 — generate a fresh 32-byte base64 token for the
# AgentService bearer scheme (ADR-006 §Agent sidecar authentication /
# plan-006 T38). Prints the token + a checklist so the operator can follow
# the runbook without re-reading it every time.
#
# Usage: .\rotate-agent-token.ps1
#
# No state is written: the runbook is intentionally pipeline-agnostic
# (kubectl / helm / terraform / docker-compose all work the same way —
# set AGENT_SERVICE_TOKEN_NEXT first, roll, promote, clear).

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$bytes = [byte[]]::new(32)
[System.Security.Cryptography.RandomNumberGenerator]::Fill($bytes)
$token = [Convert]::ToBase64String($bytes)

Write-Host "New agent-service token (32-byte base64):`n"
Write-Host "  $token`n"
Write-Host @"
Rotation steps - see docs/runbooks/rotate-agent-service-token.md:

  1. Set AGENT_SERVICE_TOKEN_NEXT=<new> on both the api and agent Deployments.
  2. Roll the api pods, then the agent pods. Wait until both report READY.
  3. Promote: move <new> to AGENT_SERVICE_TOKEN on both deployments, clear
     AGENT_SERVICE_TOKEN_NEXT.
  4. Roll again to pick up the promoted value.
  5. Watch the audit query in the runbook for any "agent_service=true" entry
     paired with a bearer-mismatch 401 - indicates a pod missed the rollout.
"@
