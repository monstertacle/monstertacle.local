# Controller transition and completion delivery

**Baseline** Local v0.1.0 (`a07b696`), its released Multisession packages at 0.2.0-alpha.10, Hosting `3539568`, Communication `66036b4`, and Codex CLI/app-server 0.174.0. Linux probes used a disposable profile, pinned loopback OpenSSH, a synthetic ACP peer and a synthetic Responses model. The desktop app and a physical phone were outside those probes.

## Evidence driving the design

| Behavior examined | Observation | Consequence |
| --- | --- | --- |
| Authorized client submission | A synthetic model selected Local's tool through the real Codex app-server. The harness answered the approval request for the fixture task. The MCP request contained a host-supplied thread ID matching the submitting thread. A separate read-only connection resumed that thread and retrieved the result by UUID. | Bind an explicitly enrolled route to the principal and workspace. MCP metadata supplies correlation only. Other clients can omit it. Preserve lookup for clients using no return route. |
| Completion delivered twice | The harness sent the same terminal event twice through `turn/start.toolOutput`. Each call targeted the idle original conversation and created a distinct completed turn. The native task executed once. | Give delivery its own durable state and replay policy. Keep the task UUID, event ID and Codex turn ID distinct. |
| Lost response | The harness discarded the turn-start response after the server accepted the event, waited for completion as a test observer, then terminated the client. A new process resumed the thread and found one matching typed tool output and its turn ID without resending. | Positive history can reconcile an uncertain delivery. Incomplete history or multiple matches require a decision. A disconnected phone may never display even an accepted turn. |
| Workspace ownership | Reusing an identical workspace, UUID and input under two different private Local state roots executed the synthetic task twice. | Fix the owner and state root before accepting a request. Parallel observation is safe. Sending work to both controllers requires separate admission and can repeat effects. |
| Distributed work | Hosting exposes scoped listing, cancellation, artifact reads and digest-bound result acceptance. Its broker owns a separate session namespace. | Reuse Hosting for workloads that need those contracts. Verify consumer semantics before routing them there. |

## Ownership and storage

A recoverable association between Local admission, the route and the eventual terminal event is required. A durable admission intent plus reconciliation against the SDK's authoritative request record is one option when the stores cannot share a transaction. Test crashes on both sides of each write. Use canonical event bytes with a per-subscription cursor, bounded reads, retained acknowledgements and explicit gap handling. Do not retain prompts, credentials or full results in a notification. A revoked destination must lose access on subsequent operations, including pending and resumed deliveries.

Compose the published delivery checkpoint for ordered stage, send, uncertain outcome and acknowledgement of exact bytes. The event source, destination registration and authorization belong to the host. A checkpoint alone cannot discover completed jobs. The desktop adapter should use a supported host-local connection and correlate the returned turn ID. For an active regular turn Codex can queue multiple outputs into that turn. Bind each receipt to the exact event and typed item, with trustworthy sender provenance or a protected per-attempt correlation value. A tool name and a turn ID alone cannot authenticate its author. Treat archived, missing and inaccessible threads explicitly. Bound retries, reconciliation work and retained metadata.

Transfer execution custody and delivery custody independently. A read-only archive may retain old work while its original sender drains events through a fixed cutoff. Use disjoint event ranges or a mutually enforced ownership handoff before starting a replacement sender. An event left in Sending stays ambiguous across the handoff.

Keep the provider and delivery adapter separate. Returning to a Codex conversation says nothing about which agent performed the task. Before moving a stateful provider, qualify native identity, model/profile, permission prompts, cancellation and uncertain outcomes across restart.

## Qualification

Use isolated source lanes for a write pilot. Exercise disconnect before/after dispatch, controller restart, missing/duplicate history, revoked rights on reconnect and during an open connection, changed workspace scope, simultaneous events and rollback with work in flight. Validate the desktop receiving path on its target OS and repeat from a physical phone. Keep read-only history available at the previous owner until its retention and access obligations are discharged. The [tasks](tasks.md) bind each acceptance to its responsible component.

## Source contracts

- [Local admission and result certainty at the released revision](https://github.com/monstertacle/monstertacle.local/blob/a07b696138ab2650e811f213f60618e863269626/src/Monstertacle.Local/LocalRuntime.cs) and [Local ACP execution](https://github.com/monstertacle/monstertacle.local/blob/a07b696138ab2650e811f213f60618e863269626/src/Monstertacle.Local/AcpProvider.cs)
- [Multisession delivery checkpoint](https://github.com/monstertacle/monstertacle.multisession/blob/e0169cc8502f7f2d658beb3c6409b1725a2c226d/src/Monstertacle.Multisession.Checkpoints.Delivery/IDeliveryCheckpoint.cs)
- [Hosting session and artifact operations](https://github.com/monstertacle/monstertacle.hosting/blob/3539568ed6625fb6109d9205c08f88a8076c9e51/src/Monstertacle.Hosting.McpHost/SessionTools.cs) and [Communication host responsibilities](https://github.com/monstertacle/monstertacle.communication/blob/66036b44b4fe3812d1b0d8960ad95af3bab0fd1f/README.md)
- [Codex App Server](https://learn.chatgpt.com/docs/app-server) and [mobile remote connections](https://learn.chatgpt.com/docs/remote-connections)

## Constitution check

Preserve one writer, execution certainty, destination trust and private state. Require the existing cross-platform Codemetr, coverage, mutation and secret gates and independent runtime and measurement review for implementation. This plan introduces no runtime capability.
