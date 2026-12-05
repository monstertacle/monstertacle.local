# Desktop delivery plan

Local 0.1.0 provides independent request execution. Feature 007 supplies an ordered, revocable `local_events(after)` feed. Consume it using the published MCP client over an operator-configured stdio command, which can run a pinned SSH alias. Place the route manifest and checkpoint in a separate private state directory. Each enrolled subscription has a single desktop custodian. Reinitializing elsewhere requires the delivery custody transfer described in feature 006.

Use the published Multisession delivery checkpoint 0.2.0-alpha.10. Owner open converts interrupted Sending to Uncertain. Its AcceptAsync transition accepts only Sending. Separate initialization from inspection opens for subsequent steps. OpenExistingAsync preserves Sending and takes the exclusive lease. Treat Sending as ambiguous across every step. Read-only reconciliation can complete its outstanding acceptance with the exact staged bytes. Fail closed if checkpoint state is absent. The checkpoint retains the most recent receipt. Historical retention beyond this interface requires separate archival.

Connect a WebSocket client directly to the configured private Unix socket of the running Codex app server. Use bounded protocol messages and deadlines. Use only a previously materialized, unarchived, explicitly selected thread. Avoid changes to its execution settings. Check full persisted history in a bounded window, including evidence of uniqueness. No automatic resend, model-approval response, or desktop listener installation is part of this adapter. Source authorization is checked immediately before destination work; revocation cannot recall a send already in flight.

Qualify Linux fixtures with a disposable app server and deterministic local model. Unit tests cover exact receipt matching, incomplete histories, feed validation and the SDK state machine. Measure structural, coverage and mutation gates on the composed change. Windows desktop integration and physical-device visibility need independent platform acceptance.

## Operator setup

Assign one subscription to one desktop and record its authoritative state directory. Create that directory outside workspaces, accessible only to the OS user. On Linux use mode 0700 on the directory and 0600 on its `route.json`. Give it the five UUIDs from the source enrollment. Set `socket` to the absolute path of the enrolled, access-controlled Unix socket. Bind the read command to its authoritative source state root as well as the workspace and grant. The `feed` command runs directly with an argument vector. Use an absolute executable and an already-authorized read-only MCP route. A minimal manifest has this shape:

```json
{
  "destination": {
    "subscription": "11111111-1111-4111-8111-111111111111",
    "installation": "22222222-2222-4222-8222-222222222222",
    "principal": "33333333-3333-4333-8333-333333333333",
    "workspace": "44444444-4444-4444-8444-444444444444",
    "conversation": "55555555-5555-4555-8555-555555555555"
  },
  "socket": "/absolute/private/desktop.sock",
  "feed": { "executable": "/usr/bin/ssh", "arguments": ["-T", "subscribed-reader"] }
}
```

The example SSH alias must enforce the enrolled source workspace and subscription and verify the host key. An installation on the same machine can supply its absolute Local executable and `mcp --stdio --workspace DIR --subscription UUID` as separate arguments. The workspace UUID is the source workspace's trust scope. The conversation UUID comes from the operator's chosen saved conversation. The sender checks both and never searches for a similar name. Only enroll conversations whose effective tool and approval policies permit the model turn caused by `turn/start.toolOutput`.

Run `monstertacle desktop-init PRIVATE_ROUTE_DIRECTORY` once while establishing custody. Run `monstertacle desktop-step PRIVATE_ROUTE_DIRECTORY` on demand or through an operator-managed periodic process. Each successful step accepts at most one event. An idle step reports the cursor and the last receipt, when present. Receipts bind the canonical packet and its digest to a turn and item. Exit 3 retains the pending bytes when the bounded history cannot prove receipt or safe preparation. The next step checks history again. A previously observed event from the same route also blocks a fresh attempt, including after a stale backup. The sender reports `event_already_observed` and preserves the pending position for operator reconciliation. An earlier attempt cannot acknowledge the new staged bytes. Connection errors leave the checkpoint available for the same operation. The adapter verifies up to fifteen pages of 32 complete turns before sending and up to sixteen pages after a send. App-server replies must fit one MiB each. The command deadline is thirty seconds.

Exit 4 signals an absent or incomplete channel. Recover its latest authoritative private directory including enrollment marker, database and observed turn. A stale copy requires external reconciliation of sends after that copy. Do not initialize a replacement sender or restore an older cursor while another custodian or unresolved attempt exists. The SDK lease prevents concurrent use of this checkpoint. The deployment operator enforces custody across machines and independent state directories. A new endpoint, executable, argument list or route binding requires a reconciled handover.

## Runtime qualification

A disposable Linux run used Codex app-server 0.174.0 on a private Unix socket and a deterministic loopback Responses fixture. The app-server history contained more than 64 saved turns. A transport relay dropped the successful `turn/start` response. A fresh Local process recovered the exact turn from the dropped response and the saved item ID. The observer counted one typed output for the event. A second fixture queued an unrelated tool output into an active regular turn alongside the product event. The two saved item IDs differed and Local acknowledged the enrolled event's item. In a separate end-to-end run a scoped Local MCP subscription supplied a completed fixture request. Its output digest matched the received notification, the native peer recorded one dispatch, and source revocation refused the next read.

The v0.2.0 main workflow passed native tests, quality checks and mutation runs on Linux x64 and Windows x64 at `852c268486ede27dbe5457370bba59745e8746da`. The separate Windows receipt probe built `65e1f3a3a09b20c9adf7eaf718a374855e48502b`, which has the same Git tree as the release commit. On a disposable Windows x64 runner, the probe used Codex app-server 0.174.0, submitted a fixture request through the bound workspace and verified the typed receipt in the enrolled saved conversation. Active-turn policy in a particular deployment and visibility on its paired phone remain operator acceptance under [T007](../006-controller-transition/tasks.md). [Release workflow](https://github.com/monstertacle/monstertacle.local/actions/runs/47549129359) · [Windows receipt probe](https://github.com/monstertacle/monstertacle.local/actions/runs/47544670659)

Runtime review identified checkpoint loss after initialization and long saved conversations. A separate enrollment marker now makes isolated database loss a restore operation. Bounded paginated preflight stops before `MarkSendingAsync` when the saved history exceeds the budget. The regression tests exercise both findings, conflicting attempts and saved output from unrelated senders.

A disposable writer handover used two distinct source state roots and one desktop checkpoint. The harness terminated the sender after Codex accepted the tool output and before the successful response reached the sender. The checkpoint kept its Sending phase, original event bytes, attempt and cursor throughout drain, change of writer and reverse drain. After rollback, the same checkpoint reconciled through the original source. Inspection of the socket traffic showed only destination verification and history reads during recovery. The recovered turn matched the intercepted response. Each authorized fixture task dispatched once, and the original event appeared once in saved history.
