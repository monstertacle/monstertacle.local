# Continue a workspace-owned native session

A workspace operator can send another task into the native conversation established by a successful Local request. A follow-up has its own durable request ID, result and digest. Its predecessor is a Local request ID. Provider-native IDs and paths are never accepted as admission credentials.

1. With an agent advertising ACP v1 session loading, complete A, stop the Local host, then submit B with `run --after A --id B TASK`. The provider loads the original session in its original workspace. Only B's output contributes to its result. An ordinary run still creates its own session.
2. An identical retry of B returns B, including after a later turn, without another prompt. Concurrent distinct successors of the same predecessor admit at most one. A stale, absent, failed, uncertain or incomplete predecessor cannot authorize new work. Changing a request's input or predecessor conflicts.
3. Missing loading capabilities, missing native identity, mismatched replay events or a refused load never trigger a replacement session or prompt. Loss after a sent prompt remains uncertain. Permission requests still require the operator's configured approval policy and receive no approval from Local.
4. A workspace-wide write bridge can offer the same explicit follow-up. Limited conversation subscriptions require separately verified custody of the predecessor. Each deployed lane retains its existing writer until its workspace, agent profile and native continuity requirements have been qualified.
