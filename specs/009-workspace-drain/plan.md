# Offline transfer and rollback

Feature 006 requires one writer through a change of controller. A host shutdown can admit work again on demand. The SDK statistics port returns queued, occupied and uncertain counts from the durable SQLite state in one consistent query. Use the existing bound Local ledger and serialized admission path to close admissions before inspecting the counts. Keep the durable gate independent of client connection lifetime and the process ID.

The operator commands are available only on the local CLI. The same admission check guards all existing write transports. Preserve registration, revocation, completion delivery and reconciliation while closing new execution. Qualify against concurrent requests, stale epochs, process restart, an uncertain external effect and an interrupted acknowledgement. Document the external controller's pause, triggers, retained histories, sender custody and reversal as separate evidence in a deployment rehearsal.

## Rehearsal

A Linux rehearsal with the released external controller and a disposable enabled handover observed the original owner's persisted pause and the absence of an old reservation or native worker. Local admitted one new request once across retry. A separately interrupted request kept rollback closed until the test peer's termination had been evidenced. The old controller resumed at an idle handover and the Local result remained available at its original owner.

A second rehearsal used two independent Local state roots, one enrolled event source, one desktop checkpoint and the real Codex app-server. The destination accepted the notification before the sender was terminated. Writer ownership changed in both directions. The original delivery checkpoint retained its pending bytes and cursor, then recovered the original typed item through read-only history. Exactly one notification was sent. Physical device visibility remains a deployment acceptance.
