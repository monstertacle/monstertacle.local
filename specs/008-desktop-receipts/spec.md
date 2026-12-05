# Deliver a terminal Local event to an enrolled desktop conversation

A desktop operator can initialize one delivery channel and run one bounded step at a time. An enrollment specifies the authorized Local subscription, installation, principal, workspace and saved Codex thread, along with the private desktop socket and fixed read-only source command. A closed or unavailable desktop can resume later. Enrollment is local and grants no MCP caller any access to desktop configuration.

1. Read the next event under the current source grant. Verify route fields, position, request and event identity, outcome, execution certainty and optional result digest. Stage exact notification bytes with a fresh unpredictable attempt identifier before sending. The tool output contains only bounded terminal metadata.
2. Address the configured thread on the existing local app server. Record acceptance only after exactly one typed tool output with the staged bytes exists in complete, bounded saved history. Persist both turn and item identifiers. A matching message from a user or an assistant cannot confirm delivery.
3. After any possible write, an interrupted client can only reconcile. Missing, duplicate, incomplete or inaccessible history retains the outstanding event. Restart and concurrent invocations must never create a second send. Refuse mismatched, missing or revoked source grants, offline routes and archived threads.

An accepted event documents persisted delivery. Model actions, result acceptance and visibility on another device require separate authority or observation. The destination operator must authorize a tool-output turn under the conversation's effective execution policy. The adapter implements no approval responder.
