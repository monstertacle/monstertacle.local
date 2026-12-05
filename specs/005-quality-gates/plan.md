# Implementation plan for quality gates

Use pinned local .NET tools, checksum-verified compiler capture and project-wide thresholds. Obtain a fresh test run for coverage. Reconcile authored files with measured files and fail on incomplete analysis. Give Stryker an isolated output directory and import its report with a source-inventory and digest check. Run quality and mutation jobs independently on each supported OS. Require their results for main.

## Constitution check

Apply all six principles, including evidence for both engineering quality and private state. No secret-bearing runtime or test configuration belongs in reports.

## Review and verification

One reviewer challenges IPC, recovery, storage and ACP boundaries. The other challenges analysis scope, threshold enforcement and reproduction from a clean checkout. Reproduce the rejected dependency and private-file permission failures. Record native test and metric outcomes in CI.
