# Connect from another machine

For a Codex client running on the workspace host, start with the
[local stdio setup](codex.md). Use the SSH setup below when the MCP client
and the workspace owner are on different machines.

A workstation MCP client can run a local process that opens SSH to a private execution host. SSH carries the stdio MCP stream to a fixed invocation of Monstertacle.Local. Register a dedicated device key, pin the independently verified server host key, and select a dedicated account for each required trust boundary. Turn off PTY allocation and SSH forwarding. Use ordinary OpenSSH administration to install and revoke the key. Authorize the read-only capability first.

For example, the server administrator can set the key's authorized_keys options to `restrict,command="/opt/monstertacle/monstertacle mcp --stdio --workspace /srv/workspaces/review"`. Use installation-owned paths and a workspace the account is authorized to inspect. Enroll the public key after these options. For paths requiring quoting or explicit state configuration, use an administrator-controlled wrapper with fixed arguments. Do not interpolate SSH_ORIGINAL_COMMAND into a shell. Configure any second write-enabled key separately with the fixed `--allow-run` capability. A restricted key does not isolate a user who also has general shell access.

On the workstation, point the MCP client at:

```json
{"command":"ssh","args":["-T","-o","BatchMode=yes","-o","StrictHostKeyChecking=yes","monstertacle-review"]}
```

The SSH alias in the user's private config selects the host, user, key and verified host-key file. Use the same state root and workspace as the local submitter. The remote connection may close immediately after a receipt. A subsequent authorized client can look up the same ID and compare the result digest.

For OAuth clients, distributed workers and centrally issued project grants, use [Monstertacle.Hosting](https://github.com/monstertacle/monstertacle.hosting). Its HTTPS sessions have their own broker-assigned identity. Running a Hosting worker on the same machine is an independent deployment. An SSH key, a Hosting login and a provider login are separate credentials. Local exposes no public TCP listener.

## Qualifying a paired phone

The mobile app connects to an enrolled desktop. Configure the workspace MCP writer in the desktop's project, or in its enrolled remote development environment. The phone uses the desktop's existing project and permissions. The enrolled receipt adapter must reach the app-server that owns that same saved conversation. The operator must first verify the endpoint and permitted source account for this installation. [OpenAI remote connections](https://learn.chatgpt.com/docs/remote-connections) · [Receipt enrollment](../specs/008-desktop-receipts/plan.md)

Use a disposable workspace and one fresh subscription for the test. Record the mobile OS and app version, desktop OS and app version, installed Local version and the expected request ID. Keep pairing codes, keys and real chat contents out of the evidence.

1. Open a saved conversation on the paired phone. At its established desktop owner, enroll that conversation for the authenticated submitter and configure a separate fixed read grant for the single receipt sender.
2. Submit one harmless test request with a saved UUID from the phone and disconnect after admission. Observe the terminal event from the authenticated source. Verify the execution count with the disposable provider and the result digest through the authorized Local reader.
3. Reconnect to the same conversation. Check that the corresponding notification is visible exactly once. Compare the request, event and result digest with the source and the desktop receipt's turn and item. Check that a different conversation did not receive it.
4. Revoke the test subscription. Verify that an existing connection refuses another submission or event read. Preserve the checkpoint if any send is uncertain. Use the [writer transfer procedure](controller-handoff.md) to test rollback separately from a phone disconnect.

Record the observed outcome on the actual device. A server log or a successful background turn is insufficient evidence of visibility on that phone.
