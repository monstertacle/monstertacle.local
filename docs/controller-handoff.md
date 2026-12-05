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

## Export a historical Codex run

Keep the original controller responsible for its pending work, results and any remaining turns that require the same native session. An operator can verify the provenance of a successfully ended, historical Codex run while its destination Local host is already running and drained. The export never starts that host, resumes the Codex thread or submits a task.

1. Obtain the immutable terminal run record and its SHA-256 through the source owner's trusted channel. Stage an exact copy as `source-run.json` in a separate private, operator-owned directory outside the workspace. Keep its original bytes. Use owner-only permissions (on Linux, directory 0700 and files 0600). The SDK may create its ownership lock in this staging directory. Keep source archives and provider credentials elsewhere.
2. Enroll a local Codex app-server socket at the fixed name `codex.sock` inside that directory, using the original operator's protected profile outside the workspace. Verify the operating-system ownership and grant on that profile before enrolling it. Bind the latest saved, completed turn and thread from a trusted native history observation. Prepare `handoff.json` in the same private directory. The fields below are synthetic. Replace paths and identifiers with the operator's own enrollment values. Use the actual source kind, provider and model reported by the enrolled endpoint. A Codex command-line batch run identifies its source as `exec`.
3. Inspect the intended Local owner's existing drain. Supply its exact owner and epoch. The CLI checks that the same owner is drained with no outstanding requests before and after the provider read. A stopped host or missing record refuses the export. An interrupted read can be repeated after rechecking the same generation.

```json
{
  "version": 1,
  "owner": "11111111-1111-4111-8111-111111111111",
  "epoch": "22222222-2222-4222-8222-222222222222",
  "workspace": "/srv/example/work",
  "profile": "/srv/example/operator/profile",
  "run": "historical-run-1",
  "thread": "33333333-3333-4333-8333-333333333333",
  "turn": "44444444-4444-4444-8444-444444444444",
  "source": "exec",
  "provider": "example",
  "model": "example-model"
}
```

```sh
monstertacle native-export PRIVATE_DIRECTORY SOURCE_SHA256 DRAIN_EPOCH --workspace DIR
```

The output records two independent facts. The pinned source bytes associate a successful run with its native thread. The enrolled profile reports the observed completed tip of that thread. The source record has no native turn ID. It cannot establish that the source run produced the observed tip. Active or unrecognized observations, changes to the tip, incomplete provenance and a changed drain require investigation at the original owner. An unloaded view can conceal an active writer in a different Codex process.

When an authorized offline observer uses a disposable Codex 0.174.0 profile, preserve the original rollout bytes and a consistent view of that thread's native history projection from `thread_history_1.sqlite`. Take a read-only source snapshot and confine the private copy to the enrolled thread. A rollout alone can identify the thread and model while both history reads return zero turns. Treat an absent, mismatched or incomplete projection as unavailable history. Never synthesize a replacement turn from enrollment values.

The terminal source record must include its model field. An explicit JSON null produces `sourceModelStatus: "unspecified"`. A recorded model must agree with the enrolled model and is returned with status `recorded`. The report separately names the model and provider observed on the thread. Codex reports the currently configured model for a loaded thread or the latest persisted model for an unloaded one. This metadata cannot identify the model used by every historical turn.

A digest or export cannot transfer native write authority. Leave the old lane in control of work that needs its original thread. To start independent work after the normal custody checks and a separate operator approval, open the destination admission and submit a fresh request UUID without a predecessor. The new native conversation receives only the explicitly supplied task. Keep the report private because it contains historical identifiers.
