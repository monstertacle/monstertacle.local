# Native history provenance

Multisession 0.2.0-alpha.10 creates sessions in its own trust scope and persists provider references. ACP 1 can load an existing session, but the operation does not transfer its originating controller's write authority. Codex app-server 0.174.0 reports the state of the observing process. In a disposable two-process probe, the owner reported an active turn while the second process returned notLoaded for the same thread and projected its newest turn as interrupted. Local's drain epoch describes one Local ledger. The previous controller's pause and a completed run do not implement a cross-controller fence. Consequently the supported operation verifies historical provenance; its output cannot be used as a Local predecessor.

Add a CLI-only export with a protected staging directory, fixed source filename and local socket inside that directory. Require the exact destination drain epoch before and after the read, a user-pinned SHA-256 for the complete original bytes, matching provider metadata, and the last completed native turn. Use the existing SDK private-directory validation and the bounded app-server transport. Never load a provider session, send a prompt or issue a write RPC. Redact source records and private transcript fields. Keep the original account's admission, results and files under its control.

Use disposable data for the CLI and real Codex tests. Exercise swapped owner or epoch, wrong profile/workspace, active or unknown states, changed source bytes, interrupted reads, repeat after restart and after a new drain. Preserve the existing mutation and Codemetr gates. Independent reviewers cover the trust boundary and measurements.

[Multisession release](https://github.com/monstertacle/monstertacle.multisession/tree/e0169cc8502f7f2d658beb3c6409b1725a2c226d) · [ACP v1 session setup](https://agentclientprotocol.com/protocol/v1/session-setup) · [Codex app-server 0.174.0 protocol](https://github.com/openai/codex/tree/2d42293d1d32079068f1e4ed8aa70fdbf146ec01/codex-rs/app-server-protocol)


## Qualification

A Linux rehearsal used Codex 0.174.0 and codex-acp 2.13.0 with a fresh private account and a network namespace containing only a synthetic Responses service. The real CLI exported one pinned thread and completed tip with no prompt. Repetition after an explicit Local restart produced the same report. An unavailable Local host stayed stopped. Wrong profile, workspace, edited source record, active turn, changed tip and a superseded drain epoch produced no export. After an explicit reopen, one independent UUID produced one different native session, one prompt and zero session loads. Repeating the independent request returned its original digest.

Runtime review found that an ordinary admission lookup could automatically start a stopped host. The export now uses an existing local pipe exclusively. The source record binds the thread; the observed tip separately describes its saved history. Measurement review checked complete compiler contexts, product coverage and the exact changed test-fixture review. Physical devices and production migration are separate operator decisions.
