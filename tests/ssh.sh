#!/usr/bin/env bash
# Qualify private SSH transport on Linux with disposable keys and an isolated, unprivileged daemon.
set -euo pipefail
umask 077
if [[ $# != 2 ]]; then
    echo 'Usage: bash tests/ssh.sh PUBLISHED_CLI ACP_PEER_DLL' >&2
    exit 2
fi
cli=$(realpath -- "$1")
peer=$(realpath -- "$2")
# OpenSSH validates the ancestry of AuthorizedKeysFile. Place the disposable file under the account's private home.
root=$(mktemp -d "$HOME/monstertacle-ssh.XXXXXX")
workspace="$root/workspace with spaces"
mcp_test=$(realpath -- "$(dirname -- "$0")/mcp.ps1")
server=/usr/sbin/sshd
mkdir -p "$workspace"
export MONSTERTACLE_STATE_HOME="$root/state"
export MONSTERTACLE_ACP_EXECUTABLE
MONSTERTACLE_ACP_EXECUTABLE=$(command -v dotnet)
export MONSTERTACLE_ACP_ARGS
MONSTERTACLE_ACP_ARGS=$(jq -nc --arg path "$peer" '[$path]')
sshd_pid=''
cleanup() {
    local status=$?
  if [[ $status != 0 && -f "$root/sshd.log" ]]; then tail -20 "$root/sshd.log" >&2; fi
  if [[ -n "$sshd_pid" ]]; then kill "$sshd_pid" 2>/dev/null || true; wait "$sshd_pid" 2>/dev/null || true; fi
    "$cli" host-stop --workspace "$workspace" --json >/dev/null 2>&1 || true
    rm -rf -- "$root"
}
trap cleanup EXIT
if [[ ! -x "$server" ]]; then echo 'The SSH qualification requires OpenSSH server.' >&2; exit 1; fi
id=$(cat /proc/sys/kernel/random/uuid)
"$cli" run --workspace "$workspace" --id "$id" --json 'review workspace' > "$root/result.json"
jq -e --arg id "$id" '.id == $id and .output == "Reviewed workspace with spaces"' "$root/result.json" >/dev/null

ssh-keygen -q -t ed25519 -N '' -f "$root/host"
ssh-keygen -q -t ed25519 -N '' -f "$root/device"
printf 'restrict %s\n' "$(cat "$root/device.pub")" > "$root/authorized_keys"
# Bind the deployment-controlled workspace and service endpoint; never evaluate the requested command.
{
    printf '#!/usr/bin/env bash\nset -euo pipefail\n'
    printf '[[ ${SSH_ORIGINAL_COMMAND:-} == monstertacle-mcp ]] || exit 64\n'
    printf 'export MONSTERTACLE_STATE_HOME=%q\n' "$MONSTERTACLE_STATE_HOME"
    printf 'export TMPDIR=%q\n' "${TMPDIR:-/tmp}"
    printf 'exec %q mcp --stdio --workspace %q\n' "$cli" "$workspace"
} > "$root/bridge"
chmod 0700 "$root/bridge"

port=$(pwsh -NoLogo -NoProfile -NonInteractive -Command '$p=[Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, 0); $p.Start(); try { $p.LocalEndpoint.Port } finally { $p.Stop() }')
user=$(id -un)
cat > "$root/sshd_config" <<CONFIG
Port $port
ListenAddress 127.0.0.1
HostKey "$root/host"
PidFile "$root/sshd.pid"
AuthorizedKeysFile "$root/authorized_keys"
AllowUsers $user
AuthenticationMethods publickey
PubkeyAuthentication yes
PasswordAuthentication no
KbdInteractiveAuthentication no
UsePAM no
DisableForwarding yes
PermitTTY no
PermitUserRC no
PermitUserEnvironment no
ForceCommand /bin/bash $(printf '%q' "$root/bridge")
CONFIG
"$server" -t -f "$root/sshd_config"
"$server" -D -e -f "$root/sshd_config" > "$root/sshd.log" 2>&1 &
sshd_pid=$!
for _ in {1..100}; do
    [[ -s "$root/sshd.pid" ]] && break
    kill -0 "$sshd_pid"
    sleep 0.05
done
[[ -s "$root/sshd.pid" ]] || { echo 'Disposable sshd failed to become ready.' >&2; exit 1; }
printf '[127.0.0.1]:%s %s\n' "$port" "$(cut -d' ' -f1-2 "$root/host.pub")" > "$root/known_hosts"
cat > "$root/ssh_config" <<CONFIG
Host fixture
  HostName 127.0.0.1
  Port $port
  User $user
  IdentityFile "$root/device"
  IdentitiesOnly yes
  BatchMode yes
  StrictHostKeyChecking yes
  UserKnownHostsFile "$root/known_hosts"
  GlobalKnownHostsFile /dev/null
  ConnectTimeout 5
CONFIG
printf '[127.0.0.1]:%s %s\n' "$port" "$(cut -d' ' -f1-2 "$root/device.pub")" > "$root/wrong_hosts"
rc=0
LC_ALL=C ssh -F "$root/ssh_config" -o "UserKnownHostsFile=$root/wrong_hosts" -T fixture monstertacle-mcp </dev/null >/dev/null 2>"$root/mismatched.log" || rc=$?
if [[ $rc != 255 ]] || ! grep -Fq 'Host key verification failed' "$root/mismatched.log"; then
    echo 'SSH accepted an unexpected host key or failed for another reason.' >&2
    exit 1
fi
export FIXTURE_MCP_TEST="$mcp_test" FIXTURE_SSH_CONFIG="$root/ssh_config" FIXTURE_WORKSPACE="$workspace" FIXTURE_REQUEST_ID="$id"
pwsh -NoLogo -NoProfile -NonInteractive -Command '& $env:FIXTURE_MCP_TEST -Cli (Get-Command ssh).Source -Workspace $env:FIXTURE_WORKSPACE -Id $env:FIXTURE_REQUEST_ID -TransportArguments @("-F",$env:FIXTURE_SSH_CONFIG,"-T","fixture","monstertacle-mcp")'
rc=0
ssh -F "$root/ssh_config" -T fixture unexpected-command </dev/null >/dev/null 2>&1 || rc=$?
[[ $rc == 64 ]] || { echo 'Fixed SSH command policy failed.' >&2; exit 1; }
[[ $(wc -l < "$workspace/calls.txt") == 1 ]] || { echo 'Read-only transport changed workspace execution count.' >&2; exit 1; }
echo 'PASS loopback OpenSSH, pinned host, fixed workspace, read-only MCP and one original execution'
