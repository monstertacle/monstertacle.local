[CmdletBinding()]
param(
    [ValidateSet('All', 'Quality', 'Mutation')] [string] $Mode = 'All',
    [string] $Base = 'HEAD'
)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
$root = (Resolve-Path "$PSScriptRoot/..").Path
$output = Join-Path $root 'artifacts/metrics'
$problems = [Collections.Generic.List[string]]::new()
$limits = Get-Content -Raw (Join-Path $root 'codemetr-indicators.json') | ConvertFrom-Json -AsHashtable

function Read-Inventory([string] $pattern) {
    $entries = @(git -c core.quotepath=false ls-files --cached --others --exclude-standard -- $pattern)
    if ($LASTEXITCODE) { throw 'Cannot enumerate the Git working tree.' }
    foreach ($entry in $entries) {
        if (Test-Path -LiteralPath $entry -PathType Leaf) { $entry }
    }
}

function Read-StaticReport([string] $name, [string[]] $arguments) {
    $file = Join-Path $output "$name.json"
    dotnet tool run codemetr-csharp -- @arguments > $file
    $code = $LASTEXITCODE
    if ($code -gt 1) { throw "Codemetr $name failed with exit code $code." }
    $report = Get-Content -Raw -LiteralPath $file | ConvertFrom-Json -AsHashtable
    foreach ($violation in $report.violations) { Write-Host $violation.message }
    if ($code) { $problems.Add("$name has blocking findings; see $file") }
    return $report
}

function Get-ProjectContexts {
    # The NuGet tool does not distribute its MSBuild capture helper. Pin its source and bytes.
    $commit = '26d81ac90f1e2eb6ddea6e23862b0e8d0d9fa637'
    $hash = '9ca281e4e85e72c15a4d14532cd70c66ef25d16e9ddede6291112c605d1e6c97'
    $capture = Join-Path $output 'capture-solid-project.proj'
    if (!(Test-Path $capture)) {
        Invoke-WebRequest "https://raw.githubusercontent.com/codemetr/Codemetr.CSharp/$commit/scripts/capture-solid-project.proj" -OutFile $capture
    }
    if ((Get-FileHash $capture -Algorithm SHA256).Hash -ne $hash) { throw 'Codemetr compiler-capture checksum mismatch.' }
    $inventory = @(Read-Inventory '*.csproj')
    $solution = [xml](Get-Content -Raw (Join-Path $root 'Monstertacle.Local.slnx'))
    $projects = @($solution.SelectNodes('//Project') | ForEach-Object { $_.Path.Replace('\', '/') })
    if (!$projects.Count -or (Compare-Object $inventory $projects)) { throw 'The solution must include all repository C# projects.' }
    $index = 0
    foreach ($project in $projects) {
        $context = Join-Path $output "context-$index.json"
        dotnet msbuild $capture -nologo "-p:CaptureProject=$project" "-p:CaptureOutput=$context" '-p:RestoreLockedMode=true' | Out-Host
        if ($LASTEXITCODE) { throw "Compiler capture failed for $project." }
        '--project-context'
        $context
        $index++
    }
}

function Test-DesignIndicators($traits) {
    foreach ($type in $traits.wholeTypes) {
        if ($type.logicalLines -gt $limits.maxTypeLogicalLines -or $type.totalCyclomaticComplexity -gt $limits.maxTypeTotalCyclomaticComplexity) {
            $problems.Add("$($type.fullName) exceeds the logical-line or aggregate complexity limit ($($type.logicalLines) lines, $($type.totalCyclomaticComplexity) complexity).")
        }
        foreach ($member in $type.members) {
            if ($member.cognitiveComplexity -gt $limits.maxCognitiveComplexity) {
                $problems.Add("$($type.fullName).$($member.name) has cognitive complexity $($member.cognitiveComplexity).")
            }
        }
    }
    foreach ($type in $traits.cohesion) {
        if ($type.applicable -and $type.groups.Count -gt $limits.maxExplicitStateCohesionGroups) {
            $problems.Add("$($type.type) has $($type.groups.Count) disconnected explicit-state method groups.")
        }
    }
    foreach ($type in $traits.solid.s) {
        if ($type.status -eq 'review' -and $type.evidence.Count -gt $limits.maxProjectCohesionGroups) {
            $problems.Add("$($type.subject) has $($type.evidence.Count) disconnected method groups in the compiler-bound build.")
        }
    }
    foreach ($node in $traits.dependencies.types) {
        if ($node.fanIn -gt $limits.maxFanIn -or $node.fanOut -gt $limits.maxFanOut) {
            $problems.Add("$($node.type) exceeds dependency limits with fan-in $($node.fanIn) and fan-out $($node.fanOut).")
        }
    }
    if ($traits.dependencies.ambiguousTypes.Count -or $traits.dependencies.namespaceCycles.Count -or $traits.dependencies.typeCycles.Count) {
        $problems.Add('Ambiguous graph nodes or dependency cycles detected; see design.json.')
    }
    if (!$traits.wholeTypes.Count -or !$traits.cohesion.Count -or !$traits.dependencies.types.Count -or !$traits.hotspots.Count -or !$traits.memberHotspots.Count) {
        $problems.Add('Missing whole-type, cohesion, dependency or hotspot evidence.')
    }
}

function Test-Structure([string[]] $sources) {
    $context = @(Get-ProjectContexts)
    $gate = Read-StaticReport 'structure' (@('check','src','tests','--include-metrics','--solid-principle','D') + $context)
    $traits = Read-StaticReport 'design' (@('analyze','src','tests','--solid','--duplication') + $context)
    foreach ($report in @($gate, $traits)) {
        if ($report.summary.files -ne $sources.Count -or !$report.summary.types -or $report.summary.parseErrors -or $report.summary.skipped -or
            $report.completeness.inactiveFiles.Count -or $report.completeness.unmeasuredPartialDeclarations.Count) {
            $problems.Add('Static analysis skipped source files, declarations, or conditional code.')
        }
    }
    foreach ($principle in 's','o','l','i','d') {
        $binding = $traits.solidCoverage[$principle]
        if (!$binding.bindingComplete -or $binding.context -ne 'project' -or $binding.coveredFiles -ne $sources.Count -or
            $binding.compilationErrors -or $binding.violationObservations) { $problems.Add("Incomplete or violating SOLID $principle evidence.") }
    }
    & "$PSScriptRoot/metrics-solid.ps1" -Report $traits -DecisionsFile (Join-Path $root 'codemetr-solid-reviews.json')
    $clones = $traits.duplication
    if ($clones.corpusFileCount -ne $sources.Count -or !$clones.lineDuplication.eligibleLines -or $clones.unparsedFiles.Count -or
        $clones.inactiveFiles.Count -or $clones.lineDuplication.percentage -gt $limits.maxDuplicatedLinePercentage -or
        $clones.filePercentage -gt $limits.maxFilesWithClonesPercentage) { $problems.Add('Clone coverage incomplete or repository duplication exceeds limits.') }
    foreach ($file in $clones.files) {
        if ($file.lineDuplication.percentage -gt $limits.maxFileDuplicatedLinePercentage) {
            $problems.Add("$($file.file) has $($file.lineDuplication.percentage)% cloned lines.")
        }
    }
    Test-DesignIndicators $traits
    Write-Host "$($sources.Count) C# files, $($traits.summary.types) types, $($clones.lineDuplication.percentage)% cloned lines."
}

function Write-ProductDiff {
    # Cover treats a changed, excluded ACP fixture as an unmeasured product change. Supply the entire src diff,
    # including unstaged and untracked source, and retain the resolved Git identity alongside the report.
    $mergeBase = git merge-base HEAD $Base
    if ($LASTEXITCODE -or !$mergeBase) { throw "Cannot find merge base for $Base. Fetch the full history." }
    $path = Join-Path $output 'product.diff'
    git -c core.quotepath=false diff --no-ext-diff --no-renames --no-color --unified=0 $mergeBase -- src > $path
    if ($LASTEXITCODE) { throw 'Cannot build coverage diff.' }
    $untracked = @(git -c core.quotepath=false ls-files --others --exclude-standard -- 'src/*.cs')
    if ($LASTEXITCODE) { throw 'Cannot enumerate new product files.' }
    foreach ($file in $untracked) {
        git -c core.quotepath=false diff --no-index --no-color --unified=0 -- /dev/null $file >> $path
        if ($LASTEXITCODE -ne 1) { throw "Cannot build coverage diff for $file." }
    }
    $head = git rev-parse HEAD
    if ($LASTEXITCODE) { throw 'Cannot record the inspected commit.' }
    @{ base=$Base; mergeBase=$mergeBase; head=$head; untracked=$untracked; sha256=(Get-FileHash $path).Hash } |
        ConvertTo-Json | Set-Content (Join-Path $output 'diff-provenance.json')
    return $path
}

function Test-Coverage([string[]] $productSources) {
    $diff = Write-ProductDiff
    $file = Join-Path $output 'coverage.json'
    dotnet tool run codemetr-csharp-cover -- check --diff-file $diff --output $file --format text --top 15 | Out-Host
    $code = $LASTEXITCODE
    if ($code -gt 1) { throw "Coverage input or test failure ($code). See $file." }
    $report = Get-Content -Raw $file | ConvertFrom-Json -AsHashtable
    if ($code -or !$report.passed) { $problems.Add("Coverage thresholds failed; see $file") }
    $measured = @($report.types | ForEach-Object { $_.file } | Sort-Object -Unique)
    if (!$measured.Count -or (Compare-Object $productSources $measured) -or !$report.complete -or $report.provenance.source -ne 'run' -or
        $report.provenance.unreported -ne 'zero' -or $report.provenance.partial.Count -or !$report.summary.coverableLines -or !$report.summary.branches -or
        $report.summary.unreported -or $report.summary.unmapped -or $report.summary.excluded -or $report.diff.unmeasuredChange.Count) {
        $problems.Add('Coverage missed product files, executable members, branches or reliable source mapping.')
    }
    foreach ($exclusion in $report.exclusions) {
        if ($exclusion.kind -ne 'glob' -or $exclusion.pattern -notin 'artifacts/**','tests/AcpPeer/**') {
            $problems.Add('Coverage contains an undeclared exclusion.')
        }
    }
    if (!$report.provenance.testProjects.Count) { $problems.Add('Coverage evidence contains no test projects.') }
    foreach ($project in $report.provenance.testProjects) {
        if (!$project.tests.passed -or $project.tests.failed -or $project.tests.skipped -or $project.tests.total -ne $project.tests.passed) {
            $problems.Add("Coverage tests incomplete in $($project.project).")
        }
    }
}

Push-Location $root
try {
    $null = New-Item -ItemType Directory -Force $output
    foreach ($baseline in 'codemetr.baseline.json','codemetr-cover.baseline.json') {
        if (Test-Path $baseline) { throw "Qualification requires zero baselined debt; found $baseline." }
    }
    dotnet tool restore
    if ($LASTEXITCODE) { throw 'Cannot restore pinned metrics tools.' }
    $sources = @(Read-Inventory '*.cs')
    $product = @($sources | Where-Object { $_ -like 'src/*' })
    if (!$product.Count -or ($sources | Where-Object { $_ -notmatch '^(src|tests)/' })) { throw 'Authored C# must belong to the product or test inventory.' }
    if ($Mode -in 'All','Quality') { Test-Structure $sources; Test-Coverage $product }
    if ($Mode -in 'All','Mutation') { & "$PSScriptRoot/metrics-mutation.ps1" -OutputDirectory $output -ProductSources $product }
    if ($problems.Count) { throw ($problems -join [Environment]::NewLine) }
} finally { Pop-Location }
