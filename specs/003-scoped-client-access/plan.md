# Implementation plan for CLI, MCP and SSH access

Compose the official C# MCP SDK over stdio on top of the local request client. Use SSH host key verification and a restricted fixed command for the documented remote path. Keep Hosting HTTPS sessions in their own custody.

## Constitution check
Respect user-scoped state, explicit outcome certainty, bounded I/O, secret handling and the public package boundary. See [source analysis](../../docs/architecture.md).

## Verification
Use an independent JSON-RPC client to negotiate MCP, discover tools and read the original result. Verify read-only scope and rejection of an unknown workspace/job.
