#Requires -Version 7
[CmdletBinding()]param([Parameter(Mandatory)][string]$Evidence,[Parameter(Mandatory)][string]$CompanionReport,[switch]$Reviewed)
$ErrorActionPreference='Stop'
if(!$Reviewed){throw 'Review all reports against the frozen fingerprint first; then pass -Reviewed.'}
$id=Get-Content -LiteralPath (Join-Path $Evidence 'build-identity.json') -Raw | ConvertFrom-Json -AsHashtable
$reports=@{}
foreach($row in @(@('self','self/self.json'),@('renaissance','renaissance/result.json'),@('living328',$CompanionReport),@('migration328','migration328/result.json'))){
    $name,$rel=$row
    if($rel -notmatch '^[\w. +()-]+(/[\w. +()-]+)*\.json$' -or $rel.Split('/') -contains '..'){throw "Expected a relative report path: $name"}
    $file=Join-Path $Evidence $rel;$report=Get-Content -LiteralPath $file -Raw|ConvertFrom-Json
    if($report.ok -isnot [bool] -or !$report.ok -or (Test-Path -LiteralPath (Join-Path (Split-Path $file) 'fatal.txt'))){throw "Failed QA: $name"}
    $reports[$name]=@{path=$rel;sha256=(Get-FileHash -LiteralPath $file).Hash.ToLowerInvariant()}
}
$id.approved=$true;$id.reports=$reports
$file=Join-Path $Evidence 'release-evidence.json';[IO.File]::WriteAllText($file,($id|ConvertTo-Json -Depth 6))
