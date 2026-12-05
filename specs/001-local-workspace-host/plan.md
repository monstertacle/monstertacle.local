# Implementation plan for Durable local workspace host

Use one local host per canonical workspace and user state root, an exclusive native lease and an embedded SessionRuntime. Start on demand with detached OS process ownership. CLI submit, status, result, watch and cancel use the same local pipe. Cap frames, timeout and queue sizes.

## Constitution check
Respect user-scoped state, explicit outcome certainty, bounded I/O, secret handling and the public package boundary. See [source analysis](../../docs/architecture.md).

## Verification
Start two submitters, kill the client, look up the same ID, compare a conflicting retry and reopen the store after a host restart.
