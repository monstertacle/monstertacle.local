# CLI, MCP and SSH access

## Primary user story (P1)
Inspect the same job from a CLI or a separately launched MCP client, including one launched through private SSH.

## Requirements and acceptance
Expose status and result by default. Allow submission only when an operator starts the MCP bridge with explicit write permission and an explicit fixed workspace. Never accept peer-supplied paths, process arguments, executable names or provider settings. Return IDs and states as typed fields.

## Independent verification
Use an independent JSON-RPC client to negotiate MCP, discover tools and read the original result. Verify read-only scope and rejection of an unknown workspace/job.
