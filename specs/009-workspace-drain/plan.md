# Offline transfer and rollback

Feature 006 requires one writer through a change of controller. A host shutdown can admit work again on demand. The SDK statistics port returns queued, occupied and uncertain counts from the durable SQLite state in one consistent query. Use the existing bound Local ledger and serialized admission path to close admissions before inspecting the counts. Keep the durable gate independent of client connection lifetime and the process ID.

The operator commands are available only on the local CLI. The same admission check guards all existing write transports. Preserve registration, revocation, completion delivery and reconciliation while closing new execution. Qualify against concurrent requests, stale epochs, process restart, an uncertain external effect and an interrupted acknowledgement. Document the external controller's pause, triggers, retained histories, sender custody and reversal as separate evidence in a deployment rehearsal.
