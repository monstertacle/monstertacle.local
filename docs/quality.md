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

The coverage policy counts unreported product members as zero. The test-only agent fixture and generated output directories are declared explicitly. Product source must reconcile with the report inventory. Skipped tests, incomplete source mapping and baselined debt fail qualification. The mutation gate compares the fresh Stryker report's embedded source with each checked-out file, imports it into Codemetr and verifies the digest. The exclusions may account for up to 35% of generated mutants. Timeouts and mutants without coverage may each account for up to 20% of scored mutants. Pending mutants or runner errors fail the check. Reports preserve individual survivors for inspection.

The native Actions matrix builds and tests the published entry point, including detached execution, replay, recovery and MCP capabilities. Its Linux job also starts a disposable loopback OpenSSH daemon. To exercise a separately installed OpenCode, use `tests/opencode.ps1` with its local synthetic model endpoint. Production credentials are unnecessary for these tests.

## Secrets and contribution

Install Gitleaks 8.30.1 and activate `git config core.hooksPath .githooks`. The hook scans staged content, rejects private state and credential paths, and runs the quality gate on the working tree for changes to C# or its measurement rules. Branch protection checks the committed tree on both platforms. CI scans Git history with redacted output. Provider credentials stay in their protected native configuration. Publish only native archives, hashes and qualification reports. The CI identity receives read-only repository permissions.

## Critical review

The runtime reviewer reproduced concurrent cold-start failures, unprotected private state and loss of execution certainty. Regression checks cover single native dispatch under retry, private state permissions, read-only remote access and evidence-bound recovery. The metrics reviewer injected a temporary forbidden dependency and verified that the compiler-bound architecture guard failed. The probes and disposable SSH credentials belong outside the product.
