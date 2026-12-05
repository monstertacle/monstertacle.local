# Implementation plan for Structured agent execution

Implement the structured ACP v1 initialize, session/new and session/prompt exchange over process stdio. Bind the session to the host workspace and capture final turn evidence via Monstertacle.Multisession. One local request is one independent turn.

## Constitution check
Respect user-scoped state, explicit outcome certainty, bounded I/O, secret handling and the public package boundary. See [source analysis](../../docs/architecture.md).

## Verification
Qualify success, agent denial, malformed or lost reply and the caller-provided UUID through a deterministic ACP peer; check an actual OpenCode handshake separately.
