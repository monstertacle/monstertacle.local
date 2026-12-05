# Use Monstertacle.Local with Codex

Monstertacle.Local runs the workspace task in an operator-selected ACP
agent. Codex can call Local through MCP, run as that ACP agent, or do both.
This guide uses Codex for both roles on Linux. For a qualified host and
adapter combination, see the
[native continuity evidence](https://github.com/monstertacle/monstertacle.local/blob/v0.2.0/specs/010-native-continuity/plan.md).

## Bind a workspace to Codex

Install [Monstertacle.Local](https://github.com/monstertacle/monstertacle.local#install), Codex CLI, and
[`codex-acp`](https://github.com/agentclientprotocol/codex-acp). Put their
executables on PATH and configure and authenticate the Codex account that
will execute the task. Select a trusted workspace and a private state root
outside it. Local records the provider command on the first start for that
workspace and state root. Use a fresh state root for a workspace that was
previously bound to a different provider, and keep the old state and IDs
for retrieval.

```bash
set -euo pipefail
umask 077
workspace="$HOME/work/monstertacle-example"
state="$HOME/.local/state/monstertacle-example"
mkdir -p "$workspace" "$state"
local_cli=$(command -v monstertacle)
adapter=$(command -v codex-acp)
codex mcp add monstertacle_local \
    --env "MONSTERTACLE_STATE_HOME=$state" \
    --env "MONSTERTACLE_ACP_EXECUTABLE=$adapter" \
    --env 'MONSTERTACLE_ACP_ARGS=[]' \
    -- "$local_cli" mcp --stdio --workspace "$workspace"
codex mcp list
```

The bridge above exposes `local_status` and `local_result`. For a client
authorized to submit work in that workspace, add `--allow-run` at the end of
the MCP command. A write-enabled bridge can exercise the agent's configured
workspace permissions. Use a dedicated test workspace for initial validation.
See [Codex MCP configuration](https://developers.openai.com/codex/mcp).

## Submit a task and retrieve it later

In the configured client, ask `local_run` to submit a harmless task using a
fresh UUID and keep the ID. Use `local_status` and `local_result` with that ID
after reconnecting. From a shell with the same account, workspace and state
root, the following performs the equivalent independent test:

```bash
export MONSTERTACLE_STATE_HOME="$state"
export MONSTERTACLE_ACP_EXECUTABLE="$adapter"
export MONSTERTACLE_ACP_ARGS='[]'
request_id=$(cat /proc/sys/kernel/random/uuid)
printf '%s\n' "$request_id"
monstertacle run --workspace "$workspace" --id "$request_id" --detach \
    'Respond with LOCAL_OK. Do not edit files or use tools.'
monstertacle watch "$request_id" --workspace "$workspace"
monstertacle result "$request_id" --workspace "$workspace" --json
```

Save the workspace, state root and request ID. Compare the confirmed result
and SHA-256 when testing retrieval across clients. If an admission response
is lost, retry the same request ID with identical input. For continuation of
a confirmed previous Local request, see the
[continuation procedure](https://github.com/monstertacle/monstertacle.local#continue-an-existing-conversation).

## Deliver completion to an enrolled chat

Manual status and result retrieval use the request ID. To deliver a
completion automatically, enroll the intended conversation with a completion
subscription and provision one authorized receipt sender for the private
Codex app-server route. Keep its checkpoint and use the original route when
reconciling an uncertain send. Follow the
[subscription setup](completion-subscriptions.md) and
[desktop receipt procedure](../specs/008-desktop-receipts/plan.md#operator-setup).

## Verify the paired mobile route

Use the [OpenAI pairing guide](https://learn.chatgpt.com/docs/remote-connections)
and complete the [paired phone acceptance](remote.md#qualifying-a-paired-phone)
on the actual desktop and phone. Confirm one completion appears in the
intended conversation after reconnecting, then compare the request and
result digest. Native Linux and Windows qualification covers the archive
and desktop protocol evidence documented in the [release notes](https://github.com/monstertacle/monstertacle.local/releases/tag/v0.2.0).
