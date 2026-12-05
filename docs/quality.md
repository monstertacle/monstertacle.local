# Qualification

Run from the repository root with the pinned SDK, .NET 10 runtime and PowerShell 7. Use a fetched Git commit as the review base. Local qualification includes tracked, unstaged and new product source. A CI pull request uses the target commit as its base.

```sh
dotnet restore Monstertacle.Local.slnx --locked-mode
pwsh -File scripts/metrics.ps1 -Mode Quality -Base origin/main
pwsh -File scripts/metrics.ps1 -Mode Mutation
pwsh -File scripts/qualify.ps1
```

Codemetr checks every authored C# file in product and tests. The compiler-capture helper is pinned by commit and SHA-256. Every supported target must compile and every SOLID principle must bind to all measured files. Dependency rules forbid references from the local product to SharpClaw. Structural limits and banned type names are in [codemetr.json](../codemetr.json). Project-specific limits covering type size and complexity, fan-in, fan-out, cohesion, cognitive complexity and duplication are in [codemetr-indicators.json](../codemetr-indicators.json). Cyclic dependencies fail the gate. Hotspot rankings identify the location of contributing metrics. Static measures such as cohesion and SOLID indicators describe code structure and require engineering interpretation.

| Executable coverage metric | Threshold |
| --- | ---: |
| Lines / branches | 87% / 60% |
| Changed lines / changed branches | 80% / 60% |
| Each type / each member, lines | 60% / 1% |
| Maximum member CRAP | 30 |
| Minimum mutation score | 60% |

The coverage policy counts unreported product members as zero. The test-only agent fixture and generated output directories are declared explicitly. Product source must reconcile with the report inventory. Skipped tests, incomplete source mapping and baselined debt fail qualification. The mutation gate compares the fresh Stryker report's embedded source with each checked-out file, imports it into Codemetr and verifies the digest. The exclusions may account for up to 35% of generated mutants. Timeouts and mutants without coverage may each account for up to 20% of scored mutants. Pending mutants or runner errors fail the check. Reports preserve individual survivors for inspection. Each mutation run builds a private copy of the source and tests, then verifies each scored source file against the original working tree. This also identifies its processes if a mutant changes its command-line arguments. A supervisor cleans up detached test hosts when their fixture or test process ends, including after an interrupted run. At final cleanup it stops hosts first, then matches remaining ACP test peers by the exact assembly path in its private checkout. Linux qualification uses util-linux `setsid` for that supervisor.

The native Actions matrix builds and tests the published entry point, including detached execution, replay, recovery and MCP capabilities. Its Linux job also starts a disposable loopback OpenSSH daemon. To exercise a separately installed OpenCode, use `tests/opencode.ps1` with its local synthetic model endpoint. Production credentials are unnecessary for these tests.

## Secrets and contribution

Install Gitleaks 8.30.1 and activate `git config core.hooksPath .githooks`. The hook scans staged content, rejects private state and credential paths, and runs the quality gate on the working tree for changes to C# or its measurement rules. Branch protection checks the committed tree on both platforms. CI scans Git history with redacted output. Provider credentials stay in their protected native configuration. Publish only native archives, hashes and qualification reports. The CI identity receives read-only repository permissions.

## SOLID decisions

With Codemetr.CSharp.Tool 0.5.0, `analyze --solid` produces project-bound observations for S, O, L, I and D. The CLI's native blocking rule is `check --solid-principle D`. Monstertacle.Local also requires an explicit decision for every design review row, including O, L and I. Each decision identifies the principle, type or relationship, full evidence digest and reason. A new hint, changed evidence, stale decision or forbidden dependency fails CI. The digest covers the complete JSON observation including its measured source locations.

The reviewed S observations and their evidence fingerprints are recorded in [the SOLID review file](../codemetr-solid-reviews.json). The `DesktopPeer` test fixture owns a single listener and supplies its saved conversation responses. `AcpProvider` implements the five operations of the SDK provider contract. Its open and reopen methods bind the agent session. Its send method executes the turn. Inspection and cancellation return the SDK's unsupported-action outcome. Keeping those operations in the adapter reflects one protocol responsibility. The provider tests verify these outcomes. An unavailable S observation on a stateless type records the scope of the measurement. Behavioral substitution still requires tests.

The [upstream SOLID guide](https://github.com/codemetr/Codemetr.CSharp/blob/26d81ac90f1e2eb6ddea6e23862b0e8d0d9fa637/docs/solid-observations.md) describes the observations and their limits. Its 0.5.0 command reference matches the tool manifest. The [upstream runnable examples](https://github.com/codemetr/Codemetr.CSharp/blob/26d81ac90f1e2eb6ddea6e23862b0e8d0d9fa637/examples/README.md) pin 0.4.1 for earlier metrics.

## Critical review

The runtime reviewer reproduced concurrent cold-start failures, unprotected private state and loss of execution certainty. Regression checks cover single native dispatch under retry, private state permissions, read-only remote access and evidence-bound recovery. The metrics reviewer injected a temporary forbidden dependency and verified that the compiler-bound architecture guard failed. An independent compiled fixture with separate state groups, repeated enum dispatch, a directly rejecting override and disjoint interface clients produced one review row each for S, O, L and I. The repository guard rejected all four unreviewed findings. The probes and disposable SSH credentials belong outside the product.
