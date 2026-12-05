# Implementation plan for Distribution and qualification

Use the pinned .NET SDK, locked public NuGet packages, self-contained application publishing by RID, a pinned redacting staged scan and GitHub Actions on Linux and Windows.

## Constitution check
Respect user-scoped state, explicit outcome certainty, bounded I/O, secret handling and the public package boundary. See [source analysis](../../docs/architecture.md).

## Verification
Test the actual published CLI in a clean workspace, preserve the artifact and checksum and verify the CI secret scan.
