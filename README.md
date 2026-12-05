# Monstertacle.Local

Run an agent task in a trusted working directory, leave the terminal, then retrieve the same result from a shell or MCP client. The local host embeds Monstertacle.Multisession and owns the job while clients disconnect. The default agent is OpenCode through Agent Client Protocol (ACP v1).

## Install

Download the self-contained **Linux x64** or **Windows x64** archive and its checksum from [Releases](https://github.com/monstertacle/monstertacle.local/releases). CI also retains both archives in each successful [qualification run](https://github.com/monstertacle/monstertacle.local/actions/workflows/qualify.yml). Verify the archive digest and extract the entire tarball into its own directory. Add that directory to PATH. On Linux use `sha256sum -c monstertacle-linux-x64.sha256`. On Windows use `Get-FileHash -Algorithm SHA256 monstertacle-win-x64.tar.gz` and compare the digest with the downloaded checksum. Install and configure an ACP-capable executable separately.

To build from source, install the SDK in `global.json`, PowerShell 7 and run `pwsh -File scripts/qualify.ps1`. The resulting executable is `artifacts/local/monstertacle` on Linux or `artifacts/local/monstertacle.exe` on Windows. The build downloads released dependencies from NuGet.org.

## Run and reconnect

```sh
monstertacle run --workspace . --detach "Review the current changes and run the project's tests"
monstertacle status REQUEST_UUID --workspace . --json
monstertacle watch REQUEST_UUID --workspace .
monstertacle result REQUEST_UUID --workspace . --json
```

The submitter prints its UUID to stderr before sending the request. With `--detach --json`, stdout carries a durable receipt. Without `--detach`, the CLI waits for the result. For automation, generate a UUID first and pass `--id UUID`. A retry with that UUID and identical text returns the existing job. Different input under the same ID conflicts. Pass `-` as the task to read UTF-8 from stdin. Save the UUID and the workspace; status and result are scoped to that workspace. Each job is a single independent agent turn.

Results contain the complete captured agent text and its SHA-256. A successful turn records what the agent reported. Use project-specific tests or artifact checks to substantiate claims in that text. Cancel with `monstertacle cancel REQUEST_UUID`. Stopping a client that is watching only ends that observation.

## Completion subscriptions

An operator can enroll a conversation to read bounded completion metadata, including a confirmed result's SHA-256. A dedicated SSH key or local bridge grants access to the enrolled feed. Run `monstertacle events SUBSCRIPTION --after 0 --workspace DIR --json` to read its first page. See [registration, bound submission and revocation](docs/completion-subscriptions.md).

## Host configuration and recovery

The first start records the selected ACP executable and argument vector outside the workspace. Default is `opencode acp --pure` resolved from PATH. For a different ACP agent, set `MONSTERTACLE_ACP_EXECUTABLE` to an absolute executable and `MONSTERTACLE_ACP_ARGS` to a JSON string array before first use. Configure the provider's model and credentials through its private configuration. Never include a credential in an executable argument. Interactive ACP permission requests are declined. Configure the chosen agent and its workspace permissions deliberately.

The default state location is the user's local application-data directory under `Monstertacle/Local`; `MONSTERTACLE_STATE_HOME` selects an absolute private directory outside the workspace. All clients for a workspace must use the same state root and OS account. A fresh client uses the recorded executable and arguments. Only the local host may open the SQLite store. Run `monstertacle host --workspace DIR` to supervise the host in the foreground, or let submission start it on demand. `host-stop` is an explicit operator shutdown. Observe outstanding jobs before shutting down. Request timeouts start at dispatch. A powered-off computer cannot run new work.

After a lost agent response, `status` can show `Unknown`. The held writer reservation prevents another task from taking the workspace. Investigate the external operation first. Read the recovery revision with `monstertacle recovery UUID --workspace DIR --json`. Once you verified external termination, record that decision with `monstertacle confirm-ended UUID --workspace DIR --revision N --decision DECISION_UUID --reason "verified end" --evidence EVIDENCE_REFERENCE`. Use a non-secret reference to the actual evidence. Stale revisions fail. This releases the held reservation and preserves the original job outcome.

## Continue an existing conversation

With an ACP agent supporting `session/load`, pass the last successful Local request ID to `--after`. The workspace host reloads its recorded native session after a restart. Each follow-up has its own request ID, result and digest. An identical retry with the same ID, predecessor and task returns the existing request. A stale or uncertain predecessor refuses a new follow-up.

```bash
monstertacle run --workspace "$PWD" --id "$FIRST_ID" "Review the proposed change"
monstertacle run --workspace "$PWD" --after "$FIRST_ID" --id "$NEXT_ID" "Explain the first finding"
```

Generate each ID once and retain it. On a full-workspace write-enabled MCP bridge, `local_run` accepts the same predecessor in its optional `after` argument. For Codex, configure an installed ACP adapter before creating the workspace host. Under Linux the qualified combination uses the absolute path to the `codex-acp` executable, `MONSTERTACLE_ACP_ARGS='[]'`, and the operator's private Codex configuration. Local takes provider-native identity from the established session. Existing external conversations and unfinished work stay with their original owner until their own migration has been verified.

## Access from another client

For a complete example using Codex as the client or the workspace agent, see
[Use Monstertacle.Local with Codex](docs/codex.md).

For local stdio MCP, configure the command and arguments as an array:

```json
{"command":"monstertacle","args":["mcp","--stdio","--workspace","/absolute/trusted/workspace"]}
```

The default tools are `local_status` and `local_result`. An operator can add `--allow-run` at server startup to expose `local_run`. The caller supplies a request UUID and task text; the operator binds the workspace and agent. This version trusts the OS account. Written tasks can exercise that account's configured agent permissions. Keep untrusted projects or principals in separate accounts. See [SSH access](docs/remote.md) and [architecture](docs/architecture.md).

For opt-in delivery of terminal events to an enrolled Codex conversation, see the [desktop setup and recovery procedure](specs/008-desktop-receipts/plan.md#operator-setup).

## Keeping results available during a controller change

Drain the current workspace before transferring write access. The admission report names the owner and shows pending and uncertain writers. Previously accepted results and the original delivery checkpoint retain their custody. Use the [handoff and rollback procedure](docs/controller-handoff.md) to switch two enrolled owners or to prepare an external controller migration.

For a signed-in desktop with an operator-enrolled Codex app-server socket, `desktop-init` initializes its private receipt checkpoint and `desktop-step` processes or reconciles one event. See the [desktop route format and scheduling instructions](specs/008-desktop-receipts/plan.md). Installed workspace packages target Linux x64 and Windows x64. Hardware pairing and visibility on the phone require the supported desktop and mobile apps.

## Development

Activate the staged secret check with `git config core.hooksPath .githooks` and install the pinned Gitleaks version. See [quality and security](docs/quality.md), the [constitution](.specify/memory/constitution.md) and the [feature specifications](specs). The package is licensed under the [MIT license](LICENSE).

Operators can [verify sealed historical receipts](docs/historical-receipts.md) locally after retiring a previous controller.
