# Runbooks

Step-by-step procedures for operating Violet: rotating credentials, recovering from known failure modes, and (as we add them) responding to production alerts. Prefer these over tribal knowledge or long chat threads.

## Index

| Runbook | Summary |
|--------|---------|
| [Rotate the agent service bearer token](rotate-agent-service-token.md) | Two-slot rotation for `AGENT_SERVICE_TOKEN` / `AGENT_SERVICE_TOKEN_NEXT` between API and agent sidecar. |

## Conventions

- **Audience:** On-call or anyone with deploy access. Assume the reader has the repo and standard tooling (see repo root and `deploy/` for stack-specific commands).
- **Scope:** One runbook per major procedure. Link out to ADRs or design notes for background; keep the runbook focused on *what to do* and *how to verify*.
- **Naming:** Use a short kebab-case title, e.g. `thing-you-are-doing.md`.

## Alert and observability runbooks

Grafana alert rules and Loki/Prometheus context live under `deploy/observability/`. When an alert fires, the ideal experience is: short description in the alert text, then a runbook link to a file in this directory (symptoms, triage, mitigation, escalation). We add those runbooks as alerts and playbooks are finalized; the index table above will grow with them.
