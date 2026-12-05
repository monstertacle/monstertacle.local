# Architecture decision and source analysis

The public Multisession 0.2.0-alpha.10 packages expose SessionRuntime, IRequests.SubmitAsync, request certainty and platform state-directory leases. Hosting at 3539568e uses them in WorkerRuntime.OpenAsync and WorkerDispatch.PollAsync. Its Tool/Program.cs requires a Hosting MCP URL for submit, lookup and status. Hosting owns remote sessions and worker assignments. SharpClaw at cb29de59 and its client at 9add790b demonstrate project-scoped remote reads, separate write grants and a restricted SSH stdio bridge. No SharpClaw component is needed to build or run Local.

## Decision
CLI and MCP communicate with one per-user workspace host through an OS-local, current-user-only named pipe. Only the host opens the runtime store. The first request opens a session with the same ID. An explicit follow-up identifies its predecessor and receives its own durable request ID. The SDK owns reservations, submission fingerprints, persistence and recovery. The host compares the SDK's persisted fingerprint before accepting a repeated UUID. Each admitted turn goes through ACP v1 to an operator-selected agent, independently of the frontend. A structured end-turn response confirms completion. Lost contact after prompt transmission leaves uncertainty. A later client reads the same record.

A standalone CLI that opens SQLite on every call would contend with the owner and stop work on exit. A mandatory Hosting deployment would introduce an HTTPS endpoint, broker and worker for a one-machine task. The local host supplies the missing lifetime and trust boundary. The OS account, agent process and chosen workspace are trusted; untrusted principals need separate accounts/workspaces or Hosting grants. The stdio endpoint does not expose server or provider configuration. Use the existing Hosting product for distributed scheduling. The two products have independent session namespaces and state.

## Five independently verifiable features
1. Local durable admission, process lifetime and observations.
2. Structured real-agent execution and uncertain-outcome handling.
3. Scoped MCP interoperability, including private SSH access.
4. Native packages, secret protection and cross-platform qualification.
5. Blocking metrics and two independent critical reviews of runtime behavior and guard integrity.
