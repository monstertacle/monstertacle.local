[CmdletBinding()]
param(
    [Parameter(Mandatory)] [System.Collections.IDictionary] $Report,
    [Parameter(Mandatory)] [string] $DecisionsFile
)
$ErrorActionPreference = 'Stop'
$decisions = @(Get-Content -Raw -LiteralPath $DecisionsFile | ConvertFrom-Json -AsHashtable)
$seen = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
$unresolved = [Collections.Generic.List[string]]::new()
foreach ($principle in 's','o','l','i','d') {
    $scope = $Report.solidCoverage[$principle]
    Write-Host ("SOLID {0}: {1}/{2} bound files, {3} review, {4} violations, {5} unavailable." -f
        $principle.ToUpperInvariant(),$scope.coveredFiles,$scope.selectedFiles,$scope.reviewObservations,$scope.violationObservations,$scope.unavailableObservations)
    foreach ($row in $Report.solid[$principle]) {
        if ($row.status -ne 'review') { continue }
        $bytes = [Text.Encoding]::UTF8.GetBytes((ConvertTo-Json -Depth 100 -Compress -InputObject $row))
        $fingerprint = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($bytes))
        $match = @($decisions | Where-Object { $_.principle -ceq $principle -and $_.subject -ceq $row.subject -and $_.sha256 -ceq $fingerprint })
        if ($match.Count -ne 1 -or [string]::IsNullOrWhiteSpace($match[0].reason)) {
            $unresolved.Add("Review SOLID $principle in $($row.subject) [$fingerprint]. See design.json.")
        } else { $null = $seen.Add($fingerprint) }
    }
}
foreach ($decision in $decisions) {
    if (!$seen.Contains($decision.sha256)) { $unresolved.Add("Remove or re-evaluate the stale SOLID review for $($decision.subject).") }
}
if ($unresolved.Count) { throw ($unresolved -join [Environment]::NewLine) }
