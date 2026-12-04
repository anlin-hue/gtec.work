# ============================================
# GTec.Procurix Baseline ZIP Creator
# 執行前只需要修改最前面的變數
# ============================================

$SourcePath = "C:\dev\repos\wave0707\Test.Procurix"
$OutputPath = "C:\temp\BaselineZip"
$ZipName = ""

# ============================================
# 以下通常不需要修改
# ============================================

$ErrorActionPreference = "Stop"

function Resolve-FullPath {
    param([string]$Path)
    return (Resolve-Path -LiteralPath $Path).Path
}

$SourcePath = Resolve-FullPath $SourcePath

if (-not $OutputPath) {
    $OutputPath = Split-Path -Parent $SourcePath
}

if (-not (Test-Path -LiteralPath $OutputPath)) {
    New-Item -ItemType Directory -Path $OutputPath | Out-Null
}

$OutputPath = Resolve-FullPath $OutputPath

$projectName = Split-Path -Leaf $SourcePath
$timestamp = Get-Date -Format "yyyyMMdd-HHmmss"

if (-not $ZipName) {
    $ZipName = "${projectName}_UploadBaseline_${timestamp}.zip"
}

if (-not $ZipName.EndsWith(".zip", [System.StringComparison]::OrdinalIgnoreCase)) {
    $ZipName += ".zip"
}

$ZipPath = Join-Path $OutputPath $ZipName
$TempRoot = Join-Path ([System.IO.Path]::GetTempPath()) ("GTecBaseline_" + [Guid]::NewGuid().ToString("N"))
$TempProject = Join-Path $TempRoot $projectName

$ExcludedDirectoryNames = @(
    ".git",
    ".vs",
    ".idea",
    ".vscode",
    "bin",
    "obj",
    "node_modules",
    "packages",
    "TestResults",
    "artifacts",
    "publish",
    "Published",
    "logs",
    "log",
    "tmp",
    "temp",
    ".cache",
    ".nuget",
    "coverage",
    "coverage-report",
    "wwwroot\lib",
    "wwwroot\dist",
    "wwwroot\build"
)

$ExcludedFileNames = @(
    ".DS_Store",
    "Thumbs.db",
    "desktop.ini",
    "appsettings.Development.json",
    "appsettings.Local.json",
    "appsettings.local.json",
    "appsettings.Production.json",
    "secrets.json"
)

$ExcludedExtensions = @(
    ".user",
    ".suo",
    ".nupkg",
    ".snupkg",
    ".pdb",
    ".cache",
    ".tmp",
    ".temp",
    ".log",
    ".bak",
    ".backup",
    ".orig",
    ".rej",
    ".zip",
    ".7z",
    ".rar",
    ".tar",
    ".gz"
)

$ExcludedStaticExtensions = @(
    ".map",
    ".br",
    ".gz"
)

$ExcludedNamePatterns = @(
    "*.min.js",
    "*.min.css",
    "*.bundle.js",
    "*.bundle.css",
    "*.generated.*"
)

function Should-ExcludeDirectory {
    param(
        [string]$FullPath,
        [string]$RootPath
    )

    $relative = $FullPath.Substring($RootPath.Length).TrimStart('\', '/')

    if ([string]::IsNullOrWhiteSpace($relative)) {
        return $false
    }

    $segments = $relative -split '[\\/]'

    foreach ($excluded in $ExcludedDirectoryNames) {
        if ($excluded -match '[\\/]') {
            $normalizedRelative = $relative.Replace('/', '\')
            $normalizedExcluded = $excluded.Replace('/', '\')

            if (
                $normalizedRelative -ieq $normalizedExcluded -or
                $normalizedRelative.StartsWith(
                    $normalizedExcluded + '\',
                    [System.StringComparison]::OrdinalIgnoreCase
                )
            ) {
                return $true
            }
        }
        else {
            if ($segments | Where-Object { $_ -ieq $excluded }) {
                return $true
            }
        }
    }

    return $false
}

function Should-ExcludeFile {
    param(
        [System.IO.FileInfo]$File,
        [string]$RootPath
    )

    if ($ExcludedFileNames -icontains $File.Name) {
        return $true
    }

    if ($ExcludedExtensions -icontains $File.Extension) {
        return $true
    }

    if ($ExcludedStaticExtensions -icontains $File.Extension) {
        return $true
    }

    foreach ($pattern in $ExcludedNamePatterns) {
        if ($File.Name -like $pattern) {
            return $true
        }
    }

    if ($File.FullName -ieq $ZipPath) {
        return $true
    }

    if (
        $File.FullName -match '\\\.vs\\' -or
        $File.FullName -match '\\bin\\' -or
        $File.FullName -match '\\obj\\' -or
        $File.FullName -match '\\node_modules\\'
    ) {
        return $true
    }

    return $false
}

try {
    Write-Host ""
    Write-Host "GTec.Procurix baseline ZIP creator" -ForegroundColor Cyan
    Write-Host "Source : $SourcePath"
    Write-Host "Output : $ZipPath"
    Write-Host ""

    New-Item -ItemType Directory -Path $TempProject -Force | Out-Null

    $files = Get-ChildItem -LiteralPath $SourcePath -Recurse -File -Force |
        Where-Object {
            -not (Should-ExcludeDirectory -FullPath $_.DirectoryName -RootPath $SourcePath) -and
            -not (Should-ExcludeFile -File $_ -RootPath $SourcePath)
        }

    $total = $files.Count
    $current = 0

    foreach ($file in $files) {
        $current++

        $relative = $file.FullName.Substring($SourcePath.Length).TrimStart('\', '/')
        $destination = Join-Path $TempProject $relative
        $destinationDir = Split-Path -Parent $destination

        if (-not (Test-Path -LiteralPath $destinationDir)) {
            New-Item -ItemType Directory -Path $destinationDir -Force | Out-Null
        }

        Copy-Item -LiteralPath $file.FullName -Destination $destination -Force

        if ($total -gt 0) {
            $pct = [int](($current / $total) * 100)
            Write-Progress `
                -Activity "Preparing baseline files" `
                -Status "$current / $total" `
                -PercentComplete $pct
        }
    }

    Write-Progress -Activity "Preparing baseline files" -Completed

    $manifestPath = Join-Path $TempProject "_BaselinePackageManifest.txt"

    @(
        "GTec.Procurix Baseline Upload Package"
        "CreatedAt: $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')"
        "SourcePath: $SourcePath"
        "FileCount: $total"
        ""
        "Excluded directories:"
        ($ExcludedDirectoryNames | ForEach-Object { "  - $_" })
        ""
        "Excluded files:"
        ($ExcludedFileNames | ForEach-Object { "  - $_" })
        ""
        "Excluded extensions:"
        (($ExcludedExtensions + $ExcludedStaticExtensions | Sort-Object -Unique) |
            ForEach-Object { "  - $_" })
        ""
        "Excluded patterns:"
        ($ExcludedNamePatterns | ForEach-Object { "  - $_" })
        ""
        "Purpose:"
        "  Compact source baseline package for ChatGPT/project comparison."
        "  Build outputs, caches, logs, archives, user-specific files and generated static assets are omitted."
    ) | Set-Content -LiteralPath $manifestPath -Encoding UTF8

    if (Test-Path -LiteralPath $ZipPath) {
        Remove-Item -LiteralPath $ZipPath -Force
    }

    Compress-Archive `
        -Path $TempProject `
        -DestinationPath $ZipPath `
        -CompressionLevel Optimal `
        -Force

    $zipInfo = Get-Item -LiteralPath $ZipPath
    $sizeMB = [Math]::Round($zipInfo.Length / 1MB, 2)

    Write-Host ""
    Write-Host "Completed." -ForegroundColor Green
    Write-Host "ZIP: $ZipPath"
    Write-Host "Size: $sizeMB MB"
    Write-Host "Files: $total"
}
finally {
    if (Test-Path -LiteralPath $TempRoot) {
        Remove-Item `
            -LiteralPath $TempRoot `
            -Recurse `
            -Force `
            -ErrorAction SilentlyContinue
    }
}
