#requires -Version 5.1
$ErrorActionPreference = 'Stop'

# 專案路徑（視需要切換）
$TargetDirectory = 'C:\dev\repos\wave0707\Test.Procurix'
# $TargetDirectory = 'C:\dev\repos\wave0707\GTec.Procurix'

$OutputFile = Join-Path -Path $PSScriptRoot -ChildPath 'Project_Analysis.txt'
$report = [System.Collections.Generic.List[string]]::new()

if (-not (Test-Path -LiteralPath $TargetDirectory -PathType Container)) {
    throw "找不到專案目錄：$TargetDirectory"
}

function Add-ReportLines {
    param([AllowNull()][object[]]$Lines)
    foreach ($line in $Lines) {
        if ($null -ne $line) { $report.Add([string]$line) }
    }
}

$report.Add("Target Directory: $TargetDirectory")
$report.Add('')
$report.Add('=== 1. Solution Projects ===')
$slnFiles = @(Get-ChildItem -LiteralPath $TargetDirectory -File |
    Where-Object { $_.Extension -in @('.sln', '.slnx') } |
    Sort-Object Name)

if ($slnFiles.Count -eq 0) {
    $report.Add('No .sln or .slnx file found in project root.')
} elseif (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    $report.Add('dotnet CLI not found; solution list skipped.')
} else {
    foreach ($sln in $slnFiles) {
        $report.Add("--- Solution: $($sln.Name) ---")
        $slnOutput = @(& dotnet sln $sln.FullName list 2>&1)
        Add-ReportLines -Lines $slnOutput
        if ($LASTEXITCODE -ne 0) {
            $report.Add("Warning: dotnet sln list failed (exit code $LASTEXITCODE).")
        }
    }
}

$report.Add('')
$report.Add('=== 2. Project Files (.csproj) ===')
$csprojFiles = @(Get-ChildItem -LiteralPath $TargetDirectory -Filter '*.csproj' -File -Recurse |
    Where-Object { $_.FullName -notmatch '[\\/](bin|obj|\.vs|\.git)[\\/]' } |
    Sort-Object FullName)

if ($csprojFiles.Count -eq 0) { $report.Add('No .csproj files found.') }
foreach ($file in $csprojFiles) {
    $report.Add('')
    $report.Add("--- File: $($file.FullName) ---")
    Add-ReportLines -Lines @(Get-Content -LiteralPath $file.FullName -Encoding UTF8)
}

$report.Add('')
$report.Add('=== 3. Directory Structure (Depth <= 3) ===')
$root = (Get-Item -LiteralPath $TargetDirectory).FullName.TrimEnd('\', '/')
$dirs = @(Get-ChildItem -LiteralPath $root -Directory -Recurse -Depth 3 |
    Where-Object { $_.FullName -notmatch '[\\/](bin|obj|\.vs|\.git)[\\/]?' } |
    Sort-Object FullName)
foreach ($dir in $dirs) { $report.Add($dir.FullName) }

# UTF-8 BOM，方便 Windows/記事本辨識中文
$utf8Bom = [System.Text.UTF8Encoding]::new($true)
[System.IO.File]::WriteAllLines($OutputFile, $report, $utf8Bom)
Write-Host "完成！報告位置：$OutputFile" -ForegroundColor Green
