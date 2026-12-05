# Structured agent execution

## Primary user story (P1)
An operator can run a natural-language workspace task with an ACP v1 agent such as OpenCode.

## Requirements and acceptance
Select the agent executable and arguments at host startup. Advertise no client filesystem or terminal capabilities. Decline interactive permission requests. Bound protocol records and output. A lost prompt response retains uncertainty and prevents a blind second dispatch.

## Independent verification
Qualify success, agent denial, malformed or lost reply and the caller-provided UUID through a deterministic ACP peer; check an actual OpenCode handshake separately.
