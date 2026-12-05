# Native continuity implementation plan

The first Local release persists one SDK session per request. The ACP adapter already stores the confirmed native session reference but refuses to send any subsequent turn. The published Multisession contracts expose request sequence, immutable submission fingerprint, bound session and paginated requests. The existing per-workspace host serializes admissions and the SDK persists them.

- Add an optional predecessor to CLI, local IPC and the full-workspace MCP submit operation. Use existing SDK ownership, request sequences and fingerprints for admission and repeat detection. Require a confirmed complete predecessor at the end of the session for every new follow-up.
- Open each ACP process from the frozen executable and argument configuration. On a subsequent turn negotiate loading, load the confirmed ID, check the session on replay notifications and discard replay content. Create a native session only for the first turn.
- Exercise the two-process path with a disposable ACP peer and also qualify the native Codex adapter with synthetic input, a private account configuration and a controlled model transport. The latter distinguishes adapter integration from live model and physical phone acceptance.
- Run the repository's tests and Codemetr gates. Evaluate changes in runtime trust and metric coverage independently. Credentials, traces and private lane identities stay outside Git.

## Qualification evidence

The released CLI rejected the follow-up option with exit 2 before implementation. The implemented Linux entry point passed 50 Release tests plus native CLI/MCP acceptance. The independent runtime review checked admission serialization, predecessor and sequence conflicts, unknown execution after a lost prompt response, and the workspace-wide MCP write boundary.

A network-isolated Linux rehearsal used Codex 0.174.0 and @agentclientprotocol/codex-acp 2.13.0 with a read-only workspace policy and synthetic Responses service. The ACP trace contained one new session, one load and two prompts with the same native ID across a host restart. The second model request contained the first user input and assistant reply. Repeating the follow-up returned the same digest. Auxiliary model requests used by Codex were counted separately from the two session prompts. This exercise used disposable accounts and no paid model service.
