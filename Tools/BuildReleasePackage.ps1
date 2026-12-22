[CmdletBinding()]
param(
    [string]$RimWorldDir = $env:RIMWORLD_DIR,
    [string]$OutputRoot = "",
    [switch]$SkipBuild
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
if ([string]::IsNullOrWhiteSpace($OutputRoot)) {
    $OutputRoot = Join-Path $repoRoot "dist"
}

# Read modVersion from About/About.xml
[xml]$aboutXml = Get-Content -Path (Join-Path $repoRoot "About\About.xml") -Raw
$modVersion = $aboutXml.ModMetaData.modVersion
if ([string]::IsNullOrWhiteSpace($modVersion)) {
    throw "About/About.xml is missing <modVersion>."
}

Write-Host "=== Building Spoil Check v$modVersion distributable package ===" -ForegroundColor Cyan

if (-not $SkipBuild) {
    if ([string]::IsNullOrWhiteSpace($RimWorldDir)) {
        throw "Provide -RimWorldDir <path> or set the RIMWORLD_DIR environment variable (or pass -SkipBuild)."
    }

    Write-Host "[1/4] Building Release assemblies (without SPOILCHECK_QA)..." -ForegroundColor Yellow
    & dotnet build (Join-Path $repoRoot "Source\SpoilCheck\SpoilCheck.csproj") -c Release -v minimal "-p:RimWorldDir=$RimWorldDir"
    if ($LASTEXITCODE -ne 0) { throw "SpoilCheck build failed." }

    & dotnet build (Join-Path $repoRoot "Source\SpoilCheck.BridgeTools\SpoilCheck.BridgeTools.csproj") -c Release -v minimal "-p:RimWorldDir=$RimWorldDir"
    if ($LASTEXITCODE -ne 0) { throw "SpoilCheck.BridgeTools build failed." }
}

$stageDir = Join-Path $OutputRoot "SpoilCheck"
$zipPath = Join-Path $OutputRoot "SpoilCheck-$modVersion.zip"

Write-Host "[2/4] Staging clean distributable tree at $stageDir ..." -ForegroundColor Yellow
if (Test-Path $stageDir) { Remove-Item $stageDir -Recurse -Force }
if (Test-Path $zipPath) { Remove-Item $zipPath -Force }
New-Item -ItemType Directory -Path $stageDir -Force | Out-Null

function Copy-RelFile([string]$relPath) {
    $src = Join-Path $repoRoot $relPath
    if (-not (Test-Path $src)) {
        throw "Required release file missing: $relPath"
    }
    $dst = Join-Path $stageDir $relPath
    New-Item -ItemType Directory -Path (Split-Path $dst -Parent) -Force | Out-Null
    Copy-Item -Path $src -Destination $dst -Force
}

function Copy-RelDirFiltered([string]$relDir, [string[]]$excludeFileNames = @(), [string[]]$excludeExtensions = @(".pdb"), [string[]]$excludeDirNames = @("bin", "obj")) {
    $srcRoot = Join-Path $repoRoot $relDir
    if (-not (Test-Path $srcRoot)) {
        throw "Required release directory missing: $relDir"
    }
    Get-ChildItem -Path $srcRoot -Recurse -File | ForEach-Object {
        $relFromSrc = $_.FullName.Substring($srcRoot.Length).TrimStart('\', '/')
        $parts = $relFromSrc -split '[\\/]'
        foreach ($d in $excludeDirNames) {
            if ($parts -contains $d) { return }
        }
        if ($excludeFileNames -contains $_.Name) { return }
        if ($excludeExtensions -contains $_.Extension.ToLowerInvariant()) { return }

        $dst = Join-Path (Join-Path $stageDir $relDir) $relFromSrc
        New-Item -ItemType Directory -Path (Split-Path $dst -Parent) -Force | Out-Null
        Copy-Item -Path $_.FullName -Destination $dst -Force
    }
}

# Core metadata & license & public README
Copy-RelFile "About\About.xml"
Copy-RelFile "About\Preview.png"
if (Test-Path (Join-Path $repoRoot "About\ModIcon.png")) {
    Copy-RelFile "About\ModIcon.png"
}
Copy-RelFile "LoadFolders.xml"
Copy-RelFile "LICENSE"
Copy-RelFile "README.md"

# Runtime 1.7 mod payload (explicitly excluding .pdb and any stray SDK copies)
Copy-RelDirFiltered "1.7" -excludeFileNames @("RimBridgeServer.Sdk.dll") -excludeExtensions @(".pdb")

# Public bridge for modders
Copy-RelFile "PublicBridge\SpoilCheckBridge.cs"

# Clean source code (excluding QA test runner, bin, obj)
Copy-RelDirFiltered "Source\SpoilCheck" -excludeFileNames @("SpoilCheckDebugTestRunner.cs") -excludeExtensions @(".pdb", ".user")
Copy-RelDirFiltered "Source\SpoilCheck.BridgeTools" -excludeExtensions @(".pdb", ".user")

# Public bilingual documentation (EN & FR)
Copy-RelDirFiltered "Docs\en"
Copy-RelDirFiltered "Docs\fr"

Write-Host "[3/4] Running automated package hygiene & link audit..." -ForegroundColor Yellow

# 1. Verify forbidden paths do NOT exist
$forbiddenPaths = @("DemoMods", "Examples", "Tests", "Tools", ".testdata", ".git", "_art_raw", "_scratch", "TEST_RESULTS.md")
foreach ($fp in $forbiddenPaths) {
    if (Test-Path (Join-Path $stageDir $fp)) {
        throw "Hygiene failure: forbidden path found in distributable package: $fp"
    }
}

# 2. Verify no .pdb, bin, obj, or RimBridgeServer.Sdk.dll
$badFiles = Get-ChildItem -Path $stageDir -Recurse -File | Where-Object {
    $_.Extension -ieq ".pdb" -or
    $_.Name -ieq "RimBridgeServer.Sdk.dll" -or
    $_.Name -ieq "SpoilCheckDebugTestRunner.cs" -or
    $_.FullName -match '[\\/](bin|obj)[\\/]'
}
if ($badFiles) {
    throw "Hygiene failure: disallowed build/dev artifacts found: $($badFiles.FullName -join ', ')"
}

# 3. Verify no personal local paths leaked into staged text files
$leaks = Get-ChildItem -Path $stageDir -Recurse -File | Where-Object {
    $_.Extension -in @(".cs", ".csproj", ".xml", ".md", ".txt", ".json")
} | Select-String -Pattern 'F:\\|C:\\Users\\|pgailloud'
if ($leaks) {
    $leakList = ($leaks | ForEach-Object { "$($_.Path):$($_.LineNumber): $($_.Line.Trim())" }) -join "`n"
    throw "Hygiene failure: local machine/private paths detected in distributable package:`n$leakList"
}

# 4. Verify SpoilCheck.dll does NOT contain QA test runner types
$dllBytes = [System.IO.File]::ReadAllBytes((Join-Path $stageDir "1.7\Assemblies\SpoilCheck.dll"))
$dllAscii = [System.Text.Encoding]::ASCII.GetString($dllBytes)
if ($dllAscii -match "SpoilCheckDebugTestRunner|RunV12_AntiSpoilerTestingSuite|Trigger30FictionalDiscoveriesForQA") {
    throw "Hygiene failure: QA test runner symbols detected in Release SpoilCheck.dll!"
}

# 5. Verify zero broken relative Markdown links in packaged README.md and Docs/
$brokenLinks = New-Object System.Collections.Generic.List[string]
Get-ChildItem -Path $stageDir -Recurse -File -Filter "*.md" | ForEach-Object {
    $mdFile = $_
    $mdDir = $mdFile.DirectoryName
    $content = Get-Content -Path $mdFile.FullName -Raw
    $matches = [regex]::Matches($content, '\[[^\]]+\]\(([^)#\s]+)')
    foreach ($m in $matches) {
        $target = $m.Groups[1].Value
        if ($target -match '^(https?://|mailto:|steam://)') { continue }
        $resolved = Join-Path $mdDir ($target -replace '/', '\')
        if (-not (Test-Path $resolved)) {
            $relMd = $mdFile.FullName.Substring($stageDir.Length + 1)
            $brokenLinks.Add("${relMd} -> $target")
        }
    }
}
if ($brokenLinks.Count -gt 0) {
    Write-Warning "Broken relative links detected in staged package docs:`n$($brokenLinks -join "`n")"
}

Write-Host "[4/4] Creating zip archive $zipPath ..." -ForegroundColor Yellow
Compress-Archive -Path $stageDir -DestinationPath $zipPath -CompressionLevel Optimal -Force

$fileCount = (Get-ChildItem -Path $stageDir -Recurse -File).Count
$zipSizeKb = [Math]::Round((Get-Item $zipPath).Length / 1KB, 1)
Write-Host "SUCCESS: Packaged $fileCount files -> $zipPath ($zipSizeKb KB)" -ForegroundColor Green
if ($brokenLinks.Count -gt 0) {
    throw "Package audit failed due to $($brokenLinks.Count) broken relative Markdown link(s)."
}
