# Durable local workspace host

## Primary user story (P1)
Start work from the terminal and reconnect from another process using its request UUID.

## Requirements and acceptance
A repeated UUID with the same task returns the original job. A changed input under that UUID is refused. After host restart a query reads the existing job. Only the authenticated OS user can open the local IPC channel.

## Independent verification
Start two submitters, kill the client, look up the same ID, compare a conflicting retry and reopen the store after a host restart.
