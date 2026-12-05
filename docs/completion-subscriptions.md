# Completion subscriptions

The local workspace account can register one dedicated route for an installation, principal and conversation. Use a fresh subscription UUID and the conversation's actual UUID. Installations and principals are stable operator-assigned UUIDs. Keep all clients on the designated workspace owner and state root.

```text
monstertacle enroll SUBSCRIPTION INSTALLATION PRINCIPAL CONVERSATION --workspace DIR
monstertacle run --workspace DIR --id REQUEST --subscription SUBSCRIPTION --detach TASK
monstertacle events SUBSCRIPTION --after 0 --workspace DIR --json
monstertacle revoke SUBSCRIPTION --workspace DIR
```

A fixed `monstertacle mcp --stdio --workspace DIR --subscription SUBSCRIPTION` bridge exposes `local_events(after)`. The OS account or SSH forced command authenticates that bridge. The UUIDs identify the route. Configure a separate restricted credential for its intended principal. Add `--allow-run` only to an authorized submitting bridge. Its `local_run` requires the initiating host's `_meta.threadId` to match the enrolled conversation. A client without conversation metadata can continue to use an ordinary, unbound Local bridge. Enrollment, revocation and route selection are outside the bound MCP tool arguments. A routed submission starts a fresh task. Continuing a native conversation using `run --after PREVIOUS_UUID` requires the full workspace writer.

A successful page has `ok: true` and a `feed` object with `subscription`, `installation`, `principal`, `conversation`, `workspace` and `events`. Each event carries a positive `cursor`, stable `eventId`, `requestId`, SDK `state` and execution `certainty`. A confirmed complete success also carries `sha256`. The workspace UUID identifies the canonical workspace path. Scope a reader's checkpoint to its authenticated owner and route as well. A desktop dispatcher is responsible for sending events to a conversation and acknowledging the exact bytes.

Read the next page using its last event cursor. A page contains up to 32 entries in observation order. Restarting a host or rereading a page preserves published events. Reconciling on read observes the first locally terminal result available to that feed and never dispatches an unadmitted request. A future cursor returns `invalid_cursor`. A revoked subscription returns `subscription_denied` and stays revoked. An accepted event records the task's outcome independently from delivery, human review and external execution certainty.

The private ledger retains up to 256 subscriptions and 4,096 bound request identities per workspace, including revoked routes. Each subscription admits up to 64 unpublished intents. Read the feed to publish completed intents and release pending capacity. A full request ledger returns `subscription_capacity` before a new bound admission. An already accepted identical bound request remains recoverable at capacity. The operator must preserve the state root and its ledger with the runtime during backup and recovery.

The first upgrade from v0.1.0 pins a private ledger identity in the existing workspace agent configuration. Keep `agent.json`, `completion-v1.db` and the SDK runtime together in the same consistent backup. A missing, incomplete or unrelated ledger prevents the owner from starting. A pending intent reconciles only with its original SDK submission fingerprint.
