<!-- Sync impact: 1.0.0 to 1.1.0 adds Principle VI, enforceable metrics and independent critical review. Applies to plans, tasks and qualification. -->
# Monstertacle.Local Constitution

## I. Local product and explicit ownership
Ship a host and command-line entry point for a user's trusted workspace. The host owns local admission, execution profiles and the lifetime of its background process. Use the published Monstertacle.Multisession interfaces for durable requests, scheduling and execution certainty. Hosting owns distributed admission. Client disconnects never authorize replay or imply completion. An outcome with unknown external effects retains its uncertainty.

## II. Small, interoperable interfaces
Provide the same operations through CLI and explicitly bound stdio MCP. Use the official MCP SDK. Scope each MCP server to a workspace selected by its operator. Remote clients cannot change the workspace, executable, credentials or provider. Keep the local service private to its OS user. Publish no network listener by default. An enrolled SSH deployment can launch the same stdio bridge with a fixed workspace. Existing Hosting remains independently deployable. SharpClaw supplies reference behavior only.

## III. Secrets, privacy and supply chain
Never commit credentials, private keys, tokens, local provider settings, user work, session stores, prompts from real runs or production logs. Keep private state outside source workspaces. Do not copy secrets into arguments, examples, build artifacts or diagnostics. Keep provider credentials in the operator's protected provider configuration. Fail closed on missing tools or scan failures. Review staged paths and run the pinned, redacting Gitleaks scanner before commits. Scan history in CI. Use explicit dependency versions and the public package feed. Test with disposable state and synthetic input.

## IV. Maintainable implementation
Use C# and .NET with nullable references, warnings as errors and asynchronous or bounded external I/O. Use shell or PowerShell for build tooling. Implement domain rules once and keep transports, persistence and agent adapters separately testable. Keep identifiers and maintained project content in English. Use stable IDs, versioned protocol boundaries and finite resource limits. Machine-readable output goes to stdout, operational diagnostics to stderr.

## V. Specification and verification
Analyze current source and contracts before extending them. Record the evidence, user stories, failure behavior and independent acceptance tests in Spec Kit. Observe failing behavior before fixing it. Test the public entry points, including a real subprocess, disconnect, concurrent or repeated submission, host restart and scoped MCP access. Use native CI for every supported platform. A fixture verifies the protocol it exercises; a live-model claim requires a separate live-model result.

## VI. Blocking engineering metrics and independent review
Pin Codemetr, Codemetr Cover and the mutation runner. Evaluate all authored C# and collect every product file on both native platforms. Guard structure, all five SOLID analyses, dependencies, cohesion, complexity, maintainability, duplication, whole and changed coverage, CRAP and measured mutation outcomes. Incomplete evidence, tool failures and violated limits fail qualification. Review any threshold change in the same manner as a production change. Preserve meaningful behavioral assertions and keep production code free of coverage exclusions. Validate changes affecting trust boundaries or quality gates with two independent critical reviews, one on the runtime boundary and one on the measurement itself. Record findings, remedies and unresolved limitations.

## Governance
Every feature has a specification, implementation plan and tracked tasks. Review changes against all six principles. Amend this document in Git with the reason and impact. Breaking governance changes increment the major version, new rules increment minor, clarifications increment patch. Apply the same review and verification to autonomous changes.

**Version** 1.1.0 | **Ratified** 2026-12-05 | **Last amended** 2026-12-05
