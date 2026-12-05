# Change workspace writer ownership

Use one canonical workspace, operating-system account and private state root per owner. Inventory the actual client ingress, service unit, activation triggers, native session, queued and uncertain work, result store, device grants and sender checkpoint. Retain the source state and private operator configuration in a consistent backup. A transfer changes admission for future work. Historical IDs and uncertain effects keep their original authority.

## Drain a Local owner

1. Run `monstertacle drain --workspace DIR --json`. Retain the returned workspace, owner and epoch. Previously accepted work can finish. Existing CLI and MCP clients cannot submit fresh work. Clients with the original grant can still retry accepted IDs or read their results.
2. Read `monstertacle admission --workspace DIR --json`. Wait for `writersDrained: true`. The counters include queued requests, all occupied reservations and the uncertain subset of those reservations. Investigate uncertain operations through the original owner. Record an explicit recovery decision only after verifying termination.
3. Preserve the completion subscription, event source, sender and pending acknowledgement for all earlier work. A drained writer can still serve results and events. Allow that original sender to reconcile a lost receipt in the enrolled conversation. Keep its database, staged bytes and route together. Provision a separate subscription for new work at a new owner.
4. Only the operator who has verified the other owner's fence may run `monstertacle resume-admission DRAIN_EPOCH --workspace DIR`. The current epoch and an empty writer set are both required. A second drain receives a new epoch after reopening. Keep maintenance commands private to this operator.

## Two Local roots on the same machine

The release archive includes the PowerShell helper in its scripts directory. The helper takes an exclusive file lock at each pre-existing private root, validates both owner IDs, their common workspace, the exact epochs and zero outstanding writers, then opens the destination. Use the same helper and both canonical roots for all competing transfers. Serialize every maintenance operator with this procedure. The helper has no remote discovery or control over another OS account.

```powershell
./scripts/switch-workspace-owner.ps1 -Cli $cli -Workspace $workspace `
  -SourceRoot $oldRoot -SourceOwner $old.owner -SourceEpoch $old.epoch `
  -DestinationRoot $newRoot -DestinationOwner $new.owner -DestinationEpoch $new.epoch
```

Set each destination's drain before granting write access to its clients. Inspect the resulting admissions after a lost response. To roll back, first drain the new owner, inspect its requests and outstanding deliveries, then reverse the source and destination with their current epochs. Preserve existing result UUIDs at both owners. Downgrading the binary or restoring an earlier database while its counterpart can admit work invalidates this procedure.

## Replacing an external controller

Use that controller's own admission pause and keep the replacement drained. Disable or fence alternative starts including scheduled restarts, fleet registrations and remote write entrances. Verify native termination and outstanding reservations independently. An idle process or quiet queue alone cannot authorize transfer. For SharpClaw, `pause CONFIG` applies to an instance and `fleet-pause FLEET` applies to that fleet. Inspect every participating instance, active run host, registered parent wait and delivery cursor. Pausing an entire shared fleet affects its other lanes. Choose the scoped fence appropriate to its topology.

After positive evidence, open only the replacement for fresh UUIDs. Retain an authorized reader for original results and deliveries. During rollback, drain Local, verify its durable counters and reconcile the latest sender checkpoint before authorizing any writer at the previous owner. Record any mandatory remote operation, provider continuity promise or physical device route that has yet to pass its own acceptance.
