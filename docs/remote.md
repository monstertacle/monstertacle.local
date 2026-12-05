# Connect from another machine

A workstation MCP client can run a local process that opens SSH to a private execution host. SSH carries the stdio MCP stream to a fixed invocation of Monstertacle.Local. Register a dedicated device key, pin the independently verified server host key, and select a dedicated account for each required trust boundary. Turn off PTY allocation and SSH forwarding. Use ordinary OpenSSH administration to install and revoke the key. Authorize the read-only capability first.

For example, the server administrator can set the key's authorized_keys options to `restrict,command="/opt/monstertacle/monstertacle mcp --stdio --workspace /srv/workspaces/review"`. Use installation-owned paths and a workspace the account is authorized to inspect. Enroll the public key after these options. For paths requiring quoting or explicit state configuration, use an administrator-controlled wrapper with fixed arguments. Do not interpolate SSH_ORIGINAL_COMMAND into a shell. Configure any second write-enabled key separately with the fixed `--allow-run` capability. A restricted key does not isolate a user who also has general shell access.

On the workstation, point the MCP client at:

```json
{"command":"ssh","args":["-T","-o","BatchMode=yes","-o","StrictHostKeyChecking=yes","monstertacle-review"]}
```

The SSH alias in the user's private config selects the host, user, key and verified host-key file. Use the same state root and workspace as the local submitter. The remote connection may close immediately after a receipt. A subsequent authorized client can look up the same ID and compare the result digest.

For OAuth clients, distributed workers and centrally issued project grants, use [Monstertacle.Hosting](https://github.com/monstertacle/monstertacle.hosting). Its HTTPS sessions have their own broker-assigned identity. Running a Hosting worker on the same machine is an independent deployment. An SSH key, a Hosting login and a provider login are separate credentials. Local exposes no public TCP listener.
