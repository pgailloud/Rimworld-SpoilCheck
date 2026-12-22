[CmdletBinding()]
param(
    [string]$RimWorldDir = $env:RIMWORLD_DIR,
    [string]$OutputRoot = "",
    [switch]$SkipBuild
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

Add-Type -AssemblyName System.IO.Compression.FileSystem

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
if ([string]::IsNullOrWhiteSpace($OutputRoot)) {
    $OutputRoot = Join-Path $repoRoot "dist"
}

# Read modVersion & packageId from About/About.xml
[xml]$aboutXml = Get-Content -Path (Join-Path $repoRoot "About\About.xml") -Raw
$modVersion = $aboutXml.ModMetaData.modVersion
$packageId = $aboutXml.ModMetaData.packageId
if ([string]::IsNullOrWhiteSpace($modVersion)) {
    throw "About/About.xml is missing <modVersion>."
}
if ($packageId -ne "Laurient.SpoilCheck") {
    throw "Unexpected packageId in About/About.xml: '$packageId' (expected 'Laurient.SpoilCheck')."
}

Write-Host "=== Building Spoil Check v$modVersion distributable archives (Player/Dev split + Post-ZIP verification) ===" -ForegroundColor Cyan

if (-not $SkipBuild) {
    if ([string]::IsNullOrWhiteSpace($RimWorldDir)) {
        throw "Provide -RimWorldDir <path> or set the RIMWORLD_DIR environment variable (or pass -SkipBuild)."
    }

    Write-Host "[1/7] Cleaning stale PDBs and building Release assemblies (without SPOILCHECK_QA)..." -ForegroundColor Yellow
    Get-ChildItem -Path (Join-Path $repoRoot "1.7"), (Join-Path $repoRoot "DemoMods") -Recurse -Filter "*.pdb" -ErrorAction SilentlyContinue | Remove-Item -Force

    $buildProjects = @(
        "Source\SpoilCheck\SpoilCheck.csproj",
        "Source\SpoilCheck.BridgeTools\SpoilCheck.BridgeTools.csproj",
        "DemoMods\SpoilCheckDemoAlpha\Source\SpoilCheckDemoAlpha\SpoilCheckDemoAlpha.csproj",
        "DemoMods\SpoilCheckDemoBeta\Source\SpoilCheckDemoBeta\SpoilCheckDemoBeta.csproj",
        "DemoMods\SpoilCheckDemoSynergy\Source\SpoilCheckDemoSynergy\SpoilCheckDemoSynergy.csproj"
    )
    foreach ($bp in $buildProjects) {
        & dotnet build (Join-Path $repoRoot $bp) -c Release -v minimal "-p:RimWorldDir=$RimWorldDir"
        if ($LASTEXITCODE -ne 0) { throw "Release build failed: $bp" }
    }
}

$mainStageDir = Join-Path $OutputRoot "SpoilCheck"
$mainZipPath = Join-Path $OutputRoot "SpoilCheck-$modVersion.zip"
$demoStageDir = Join-Path $OutputRoot "SpoilCheck-DemoMods"
$demoZipPath = Join-Path $OutputRoot "SpoilCheck-DemoMods-$modVersion.zip"

function Copy-RelFile([string]$srcRoot, [string]$dstRoot, [string]$srcRelPath, [string]$dstRelPath = "") {
    if ([string]::IsNullOrWhiteSpace($dstRelPath)) {
        $dstRelPath = $srcRelPath
    }
    $src = Join-Path $srcRoot $srcRelPath
    if (-not (Test-Path $src)) {
        throw "Required release file missing: $srcRelPath"
    }
    $dst = Join-Path $dstRoot $dstRelPath
    New-Item -ItemType Directory -Path (Split-Path $dst -Parent) -Force | Out-Null
    Copy-Item -Path $src -Destination $dst -Force
}

function Copy-RelDirFiltered([string]$srcBase, [string]$dstBase, [string]$relDir, [string[]]$excludeFileNames = @(), [string[]]$excludeExtensions = @(".pdb", ".user"), [string[]]$excludeDirNames = @("bin", "obj")) {
    $srcRoot = Join-Path $srcBase $relDir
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

        $dst = Join-Path (Join-Path $dstBase $relDir) $relFromSrc
        New-Item -ItemType Directory -Path (Split-Path $dst -Parent) -Force | Out-Null
        Copy-Item -Path $_.FullName -Destination $dst -Force
    }
}

function Test-BinaryHygiene([string]$rootDir, [bool]$checkQaSymbols) {
    $dlls = Get-ChildItem -Path $rootDir -Recurse -File -Filter "*.dll"
    if (-not $dlls) {
        throw "Audit failure: no .dll files found in $rootDir"
    }
    $pathPattern = '(?:[A-Za-z]:\\[^\x00-\x1F"<>|]{3,200}|[^\x00-\x1F"<>|\s]{2,120}\.pdb\b|/Users/[^\x00-\x1F"<>|]{2,120}|/home/[^\x00-\x1F"<>|]{2,120}|\\Users\\[^\x00-\x1F"<>|]{2,120})'
    $qaPattern = 'SpoilCheckDebugTestRunner|RunV12_AntiSpoilerTestingSuite|Trigger30FictionalDiscoveriesForQA'

    foreach ($dll in $dlls) {
        $rel = $dll.FullName.Substring($rootDir.Length + 1)
        $bytes = [System.IO.File]::ReadAllBytes($dll.FullName)

        # Extract printable ASCII runs (>= 4 chars) and UTF-16LE runs (>= 4 chars) to avoid false positives on raw PE bytes
        $asciiRuns = ([regex]::Matches([System.Text.Encoding]::ASCII.GetString($bytes), '[\x20-\x7E]{4,}') | ForEach-Object { $_.Value }) -join "`n"
        $utf16Runs = ([regex]::Matches([System.Text.Encoding]::Unicode.GetString($bytes), '[\x20-\x7E]{4,}') | ForEach-Object { $_.Value }) -join "`n"

        $asciiPathHits = [regex]::Matches($asciiRuns, $pathPattern) | ForEach-Object { $_.Value } | Select-Object -Unique
        $utf16PathHits = [regex]::Matches($utf16Runs, $pathPattern) | ForEach-Object { $_.Value } | Select-Object -Unique

        if ($asciiPathHits -or $utf16PathHits) {
            $allHits = @($asciiPathHits) + @($utf16PathHits) | Select-Object -Unique
            throw "Binary hygiene failure in ${rel}: local path or PDB reference embedded -> $($allHits -join ' | ')"
        }

        if ($checkQaSymbols -and ($asciiRuns -match $qaPattern -or $utf16Runs -match $qaPattern)) {
            throw "Binary hygiene failure in ${rel}: QA test runner symbols detected in public Release binary!"
        }
    }
}

function Test-XmlValidity([string]$rootDir) {
    $xmlFiles = Get-ChildItem -Path $rootDir -Recurse -File -Filter "*.xml"
    foreach ($xf in $xmlFiles) {
        try {
            $null = [xml](Get-Content -Path $xf.FullName -Raw)
        }
        catch {
            $rel = $xf.FullName.Substring($rootDir.Length + 1)
            throw "XML validity failure in ${rel}: $($_.Exception.Message)"
        }
    }
}

function Test-TextAndLinksHygiene([string]$rootDir, [bool]$auditLinks) {
    # 1. Check no .pdb, .user, .cs (dev sources), bin, obj, or stray RimBridgeServer.Sdk.dll
    $badFiles = Get-ChildItem -Path $rootDir -Recurse -File | Where-Object {
        $_.Extension -ieq ".pdb" -or
        $_.Extension -ieq ".user" -or
        $_.Extension -ieq ".cs" -or
        $_.Extension -ieq ".csproj" -or
        $_.Name -ieq "RimBridgeServer.Sdk.dll" -or
        $_.Name -ieq "SpoilCheckDebugTestRunner.cs" -or
        $_.FullName -match '[\\/](bin|obj)[\\/]'
    }
    if ($badFiles) {
        throw "Hygiene failure in ${rootDir}: disallowed build/dev artifacts found -> $($badFiles.FullName -join ', ')"
    }

    # 2. Check no personal local paths, Forgejo URLs, or placeholders leaked into staged text files
    $leaks = Get-ChildItem -Path $rootDir -Recurse -File | Where-Object {
        $_.Extension -in @(".xml", ".md", ".txt", ".json")
    } | Select-String -Pattern 'F:\\|C:\\Users\\|/Users/|/home/|pgailloud\.ch|forgejo|<GITHUB_ACCOUNT>|<COMPTE-GITHUB>'
    if ($leaks) {
        $leakList = ($leaks | ForEach-Object { "$($_.Path):$($_.LineNumber): $($_.Line.Trim())" }) -join "`n"
        throw "Text hygiene failure in ${rootDir}: local/private path, Forgejo ref, or placeholder detected:`n$leakList"
    }

    # 3. Verify zero broken relative Markdown links inside staged package
    if ($auditLinks) {
        $brokenLinks = New-Object System.Collections.Generic.List[string]
        Get-ChildItem -Path $rootDir -Recurse -File -Filter "*.md" | ForEach-Object {
            $mdFile = $_
            $mdDir = $mdFile.DirectoryName
            $content = Get-Content -Path $mdFile.FullName -Raw
            $matches = [regex]::Matches($content, '\[[^\]]+\]\(([^)#\s]+)')
            foreach ($m in $matches) {
                $target = $m.Groups[1].Value
                if ($target -match '^(https?://|mailto:|steam://)') { continue }
                $resolved = Join-Path $mdDir ($target -replace '/', '\')
                if (-not (Test-Path $resolved)) {
                    $relMd = $mdFile.FullName.Substring($rootDir.Length + 1)
                    $brokenLinks.Add("${relMd} -> $target")
                }
            }
        }
        if ($brokenLinks.Count -gt 0) {
            throw "Markdown link audit failed in ${rootDir}: $($brokenLinks.Count) broken relative link(s):`n$($brokenLinks -join "`n")"
        }

        # 4. Verify GitHub /tree/main/ (directory) vs /blob/main/ (file) accuracy against repo layout
        $badGhLinks = New-Object System.Collections.Generic.List[string]
        Get-ChildItem -Path $rootDir -Recurse -File -Filter "*.md" | ForEach-Object {
            $mdFile = $_
            $content = Get-Content -Path $mdFile.FullName -Raw
            $ghMatches = [regex]::Matches($content, 'https://github\.com/pgailloud/Rimworld-SpoilCheck/(tree|blob)/main/([^\s)\]`"''>]+)')
            foreach ($gm in $ghMatches) {
                $kind = $gm.Groups[1].Value
                $ghRel = $gm.Groups[2].Value.TrimEnd('/')
                $repoTarget = Join-Path $repoRoot ($ghRel -replace '/', '\')
                $relMd = $mdFile.FullName.Substring($rootDir.Length + 1)
                if (-not (Test-Path $repoTarget)) {
                    $badGhLinks.Add("${relMd} -> GitHub target does not exist in repo: $kind/main/$ghRel")
                }
                else {
                    $isDir = (Get-Item $repoTarget).PSIsContainer
                    if ($kind -eq "tree" -and -not $isDir) {
                        $badGhLinks.Add("${relMd} -> Expected /blob/main/ for file, found /tree/main/$ghRel")
                    }
                    elseif ($kind -eq "blob" -and $isDir) {
                        $badGhLinks.Add("${relMd} -> Expected /tree/main/ for directory, found /blob/main/$ghRel")
                    }
                }
            }
        }
        if ($badGhLinks.Count -gt 0) {
            throw "GitHub URL tree/blob audit failed in ${rootDir}:`n$($badGhLinks -join "`n")"
        }
    }
}

function Test-MainPackageLayout([string]$rootDir) {
    $forbiddenMainPaths = @(
        "Source", "PublicBridge", "Docs",
        "DemoMods", "Examples", "Tests", "Tools",
        "Spoilers", "bin", "obj", ".testdata", ".git", "_art_raw", "_scratch", "TEST_RESULTS.md"
    )
    foreach ($fp in $forbiddenMainPaths) {
        if (Test-Path (Join-Path $rootDir $fp)) {
            throw "Layout failure: forbidden path found in player package: $fp"
        }
    }

    $allowedTopLevel = @("1.7", "About", "LICENSE", "LoadFolders.xml", "README.md") | Sort-Object
    $actualTopLevel = @(Get-ChildItem -Path $rootDir -Force | Select-Object -ExpandProperty Name | Sort-Object)
    $topDiff = Compare-Object -ReferenceObject $allowedTopLevel -DifferenceObject $actualTopLevel
    if ($topDiff) {
        throw "Layout failure in ${rootDir}: top-level entries do not match allow-list! Expected=[$($allowedTopLevel -join ', ')] Actual=[$($actualTopLevel -join ', ')]"
    }

    $requiredRuntimeFiles = @(
        "About\About.xml",
        "About\Preview.png",
        "About\ModIcon.png",
        "1.7\Assemblies\SpoilCheck.dll",
        "1.7\BridgeTools\SpoilCheck.BridgeTools.dll",
        "LoadFolders.xml",
        "LICENSE",
        "README.md"
    )
    foreach ($rf in $requiredRuntimeFiles) {
        if (-not (Test-Path (Join-Path $rootDir $rf))) {
            throw "Layout failure in ${rootDir}: required runtime file missing -> $rf"
        }
    }
}

function Test-DemoPackageLayout([string]$rootDir, [string[]]$demoNames) {
    if (Test-Path (Join-Path $rootDir "SpoilCheck")) {
        throw "Layout failure: demo package must NOT embed a copy of the SpoilCheck framework!"
    }
    $actualTopLevel = @(Get-ChildItem -Path $rootDir -Force | Select-Object -ExpandProperty Name | Sort-Object)
    $expectedTopLevel = @($demoNames | Sort-Object)
    $topDiff = Compare-Object -ReferenceObject $expectedTopLevel -DifferenceObject $actualTopLevel
    if ($topDiff) {
        throw "Layout failure in ${rootDir}: demo top-level folders mismatch! Expected=[$($expectedTopLevel -join ', ')] Actual=[$($actualTopLevel -join ', ')]"
    }

    foreach ($dm in $demoNames) {
        foreach ($forbiddenDemoSub in @("Source", "Spoilers", "PublicBridge", "Docs", "bin", "obj")) {
            if (Test-Path (Join-Path $rootDir "$dm\$forbiddenDemoSub")) {
                throw "Layout failure: forbidden folder '$forbiddenDemoSub' found in demo package '$dm'"
            }
        }
        $dllMatches = Get-ChildItem -Path (Join-Path $rootDir "$dm\1.7\Assemblies") -Filter "*.dll" -ErrorAction SilentlyContinue
        if (-not $dllMatches) {
            throw "Layout failure: demo mod '$dm' is missing its compiled 1.7 assembly!"
        }
    }
}

function Get-RelativeFileHashMap([string]$baseDir) {
    $map = @{}
    Get-ChildItem -Path $baseDir -Recurse -File | ForEach-Object {
        $rel = $_.FullName.Substring($baseDir.Length).TrimStart('\', '/') -replace '\\', '/'
        $map[$rel] = (Get-FileHash -Path $_.FullName -Algorithm SHA256).Hash
    }
    return $map
}

function Test-ZipArchivePostCreation(
    [string]$zipPath,
    [string]$stageDir,
    [string]$archiveRootSubdir,
    [string[]]$expectedRoots,
    [bool]$isMainPackage,
    [string[]]$demoNames
) {
    if (-not (Test-Path $zipPath)) {
        throw "Post-ZIP verification failed: archive does not exist -> $zipPath"
    }

    # 1. Reopen ZIP directly, verify integrity, root prefixes, and detect duplicate entries
    $seenEntries = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::OrdinalIgnoreCase)
    $fileEntryCount = 0
    $observedRoots = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::OrdinalIgnoreCase)

    $zip = [System.IO.Compression.ZipFile]::OpenRead($zipPath)
    try {
        foreach ($entry in $zip.Entries) {
            $norm = $entry.FullName -replace '\\', '/'
            if (-not $seenEntries.Add($norm)) {
                throw "Post-ZIP verification failed ($zipPath): duplicate ZIP entry detected -> $norm"
            }
            $firstSeg = ($norm -split '/')[0]
            if (-not [string]::IsNullOrWhiteSpace($firstSeg)) {
                $null = $observedRoots.Add($firstSeg)
                if ($expectedRoots -notcontains $firstSeg) {
                    throw "Post-ZIP verification failed ($zipPath): unexpected root entry '$firstSeg' (entry: $norm)"
                }
            }
            if (-not $norm.EndsWith('/')) {
                $fileEntryCount++
            }
        }
    }
    finally {
        $zip.Dispose()
    }

    if ($fileEntryCount -eq 0) {
        throw "Post-ZIP verification failed ($zipPath): archive contains zero files!"
    }
    foreach ($reqRoot in $expectedRoots) {
        if (-not $observedRoots.Contains($reqRoot)) {
            throw "Post-ZIP verification failed ($zipPath): expected root folder '$reqRoot' missing from archive!"
        }
    }

    # 2. Extract to isolated temp directory and verify exact parity (file list + per-file SHA-256 + layout + XML + text/links + DLL binary hygiene)
    $tempExtract = Join-Path ([System.IO.Path]::GetTempPath()) ("SpoilCheck_ZipAudit_" + [guid]::NewGuid().ToString("N"))
    New-Item -ItemType Directory -Path $tempExtract -Force | Out-Null
    try {
        [System.IO.Compression.ZipFile]::ExtractToDirectory($zipPath, $tempExtract)

        $extractedCompareRoot = if ([string]::IsNullOrWhiteSpace($archiveRootSubdir)) {
            $tempExtract
        }
        else {
            Join-Path $tempExtract $archiveRootSubdir
        }
        if (-not (Test-Path $extractedCompareRoot)) {
            throw "Post-ZIP verification failed ($zipPath): extracted root '$archiveRootSubdir' not found!"
        }

        $stagedMap = Get-RelativeFileHashMap $stageDir
        $extractedMap = Get-RelativeFileHashMap $extractedCompareRoot

        $missingFiles = @($stagedMap.Keys | Where-Object { -not $extractedMap.ContainsKey($_) } | Sort-Object)
        $extraFiles = @($extractedMap.Keys | Where-Object { -not $stagedMap.ContainsKey($_) } | Sort-Object)
        if ($missingFiles.Count -gt 0) {
            throw "Post-ZIP verification failed ($zipPath): $($missingFiles.Count) staged file(s) missing from ZIP -> $($missingFiles -join ', ')"
        }
        if ($extraFiles.Count -gt 0) {
            throw "Post-ZIP verification failed ($zipPath): $($extraFiles.Count) extra file(s) present in ZIP -> $($extraFiles -join ', ')"
        }
        if ($fileEntryCount -ne $stagedMap.Count) {
            throw "Post-ZIP verification failed ($zipPath): ZIP file entry count ($fileEntryCount) != staged file count ($($stagedMap.Count))"
        }

        $hashMismatches = New-Object System.Collections.Generic.List[string]
        foreach ($rel in ($stagedMap.Keys | Sort-Object)) {
            if ($stagedMap[$rel] -ne $extractedMap[$rel]) {
                $hashMismatches.Add("$rel (staged=$($stagedMap[$rel]) vs zip=$($extractedMap[$rel]))")
            }
        }
        if ($hashMismatches.Count -gt 0) {
            throw "Post-ZIP verification failed ($zipPath): SHA-256 mismatch on extracted file(s):`n$($hashMismatches -join "`n")"
        }

        if ($isMainPackage) {
            Test-MainPackageLayout $extractedCompareRoot
            Test-XmlValidity $extractedCompareRoot
            Test-TextAndLinksHygiene $extractedCompareRoot $true
            Test-BinaryHygiene $extractedCompareRoot $true
        }
        else {
            Test-DemoPackageLayout $extractedCompareRoot $demoNames
            Test-XmlValidity $extractedCompareRoot
            Test-TextAndLinksHygiene $extractedCompareRoot $false
            Test-BinaryHygiene $extractedCompareRoot $false
        }
    }
    finally {
        if (Test-Path $tempExtract) {
            Remove-Item -Path $tempExtract -Recurse -Force -ErrorAction SilentlyContinue
        }
    }
}

# --- Stage 1: Player Framework Package (dist/SpoilCheck/) — Explicit Runtime Allow-List ---
Write-Host "[2/7] Staging player framework package (explicit allow-list) at $mainStageDir ..." -ForegroundColor Yellow
if (Test-Path $mainStageDir) { Remove-Item $mainStageDir -Recurse -Force }
if (Test-Path $mainZipPath) { Remove-Item $mainZipPath -Force }
New-Item -ItemType Directory -Path $mainStageDir -Force | Out-Null

# Root & About files
Copy-RelFile $repoRoot $mainStageDir "About\About.xml"
Copy-RelFile $repoRoot $mainStageDir "About\Preview.png"
Copy-RelFile $repoRoot $mainStageDir "About\ModIcon.png"
Copy-RelFile $repoRoot $mainStageDir "LoadFolders.xml"
Copy-RelFile $repoRoot $mainStageDir "LICENSE"
Copy-RelFile $repoRoot $mainStageDir "Docs\Distribution\README_Player.md" "README.md"

# Explicit allow-list of RimWorld 1.7 runtime folders (keeps 1.7/Assemblies & 1.7/BridgeTools, excludes Source/, PublicBridge/, Docs/)
$allowedRuntimeSubdirs = @(
    "1.7\Assemblies",
    "1.7\BridgeTools",
    "1.7\Defs",
    "1.7\Languages",
    "1.7\Patches",
    "1.7\Sounds",
    "1.7\Textures"
)
foreach ($rsub in $allowedRuntimeSubdirs) {
    Copy-RelDirFiltered $repoRoot $mainStageDir $rsub -excludeFileNames @("RimBridgeServer.Sdk.dll") -excludeExtensions @(".pdb", ".user")
}

# --- Stage 2: Independent Demo Mods Package (dist/SpoilCheck-DemoMods/) ---
Write-Host "[3/7] Staging independent demo mods package at $demoStageDir ..." -ForegroundColor Yellow
if (Test-Path $demoStageDir) { Remove-Item $demoStageDir -Recurse -Force }
if (Test-Path $demoZipPath) { Remove-Item $demoZipPath -Force }
New-Item -ItemType Directory -Path $demoStageDir -Force | Out-Null

$demoModNames = @("SpoilCheckDemoAlpha", "SpoilCheckDemoBeta", "SpoilCheckDemoSynergy")
foreach ($dm in $demoModNames) {
    $dmSrc = Join-Path $repoRoot "DemoMods\$dm"
    $dmDst = Join-Path $demoStageDir $dm
    New-Item -ItemType Directory -Path $dmDst -Force | Out-Null
    Copy-RelFile $dmSrc $dmDst "About\About.xml"
    Copy-RelFile $dmSrc $dmDst "LoadFolders.xml"
    Copy-RelDirFiltered $dmSrc $dmDst "1.7" -excludeFileNames @("SpoilCheck.dll", "RimBridgeServer.Sdk.dll") -excludeExtensions @(".pdb", ".user")
}

# --- Stage 3: Pre-ZIP Audits on Staged Folders ---
Write-Host "[4/7] Running pre-ZIP layout, XML, text/link & binary (ASCII/UTF-16) audits on player package..." -ForegroundColor Yellow
Test-MainPackageLayout $mainStageDir
Test-XmlValidity $mainStageDir
Test-TextAndLinksHygiene $mainStageDir $true
Test-BinaryHygiene $mainStageDir $true

Write-Host "[5/7] Running pre-ZIP layout, XML, text & binary (ASCII/UTF-16) audits on demo mods package..." -ForegroundColor Yellow
Test-DemoPackageLayout $demoStageDir $demoModNames
Test-XmlValidity $demoStageDir
Test-TextAndLinksHygiene $demoStageDir $false
Test-BinaryHygiene $demoStageDir $false

# --- Stage 4: Create ZIP Archives ---
Write-Host "[6/7] Creating ZIP archives..." -ForegroundColor Yellow
Compress-Archive -Path $mainStageDir -DestinationPath $mainZipPath -CompressionLevel Optimal -Force
# DemoMods ZIP has the three mod folders directly at archive root (extract directly into RimWorld/Mods/)
$demoTopFolders = $demoModNames | ForEach-Object { Join-Path $demoStageDir $_ }
Compress-Archive -Path $demoTopFolders -DestinationPath $demoZipPath -CompressionLevel Optimal -Force

# --- Stage 5: Post-ZIP Reopen, Extract, SHA-256 Parity & Full Re-Audit ---
Write-Host "[7/7] Reopening and verifying BOTH produced ZIP archives (integrity, tree, per-file SHA-256, XML, links, DLL hygiene)..." -ForegroundColor Yellow
Test-ZipArchivePostCreation -zipPath $mainZipPath -stageDir $mainStageDir -archiveRootSubdir "SpoilCheck" -expectedRoots @("SpoilCheck") -isMainPackage $true -demoNames $demoModNames
Test-ZipArchivePostCreation -zipPath $demoZipPath -stageDir $demoStageDir -archiveRootSubdir "" -expectedRoots $demoModNames -isMainPackage $false -demoNames $demoModNames

$mainFiles = (Get-ChildItem -Path $mainStageDir -Recurse -File).Count
$demoFiles = (Get-ChildItem -Path $demoStageDir -Recurse -File).Count
$mainSize = (Get-Item $mainZipPath).Length
$demoSize = (Get-Item $demoZipPath).Length
$mainHash = (Get-FileHash -Path $mainZipPath -Algorithm SHA256).Hash
$demoHash = (Get-FileHash -Path $demoZipPath -Algorithm SHA256).Hash

Write-Host "POST-ZIP AUDIT PASSED: All file lists, per-file SHA-256 hashes, XML files, links, and Release DLLs verified inside both ZIPs." -ForegroundColor Cyan
Write-Host "SUCCESS: Main package     -> $mainZipPath ($mainFiles files, $mainSize bytes, SHA256=$mainHash)" -ForegroundColor Green
Write-Host "SUCCESS: DemoMods package -> $demoZipPath ($demoFiles files, $demoSize bytes, SHA256=$demoHash)" -ForegroundColor Green
