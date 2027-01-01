# SPDX-License-Identifier: GPL-3.0-or-later
# Windows x64, PowerShell 7, Zig 0.14.1, Microsoft .NET Framework 4.x compiler.
[CmdletBinding()]
param(
    [string]$Zig='zig',
    [string]$SdkZip,
    [string]$FromPackage,
    [switch]$Package,
    [switch]$CheckLocal
)
Set-StrictMode -Version Latest
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$dest=Join-Path $root ('build\'+[Guid]::NewGuid().ToString('N'))
$out=Join-Path $dest 'RogueliteRetry'
$payload=Join-Path $out 'Payload'
$tag='v3.0.0-beta.2'
$filename="RogueliteRetry-$tag-win64.zip"
$expectedLoader='4232C2BE0D0F3FF610836BD41201AF988D67E828B584ED23AA37EF5C21F4A9BD'
$expectedArchive='1DC8F6B18EA3E22A03505D1F2AB7786090F5090B3ED8F6B9DE4D5F8B60C74570'
$csc=Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if ($SdkZip -and $FromPackage) {throw 'Specify one loader source.'}
if (!$SdkZip -and !$FromPackage) { $FromPackage=Join-Path $root "downloads\$filename" }
if ($SdkZip) {
    $asset=(Resolve-Path -LiteralPath $SdkZip).Path
    if ((Get-FileHash -LiteralPath $asset).Hash -ne $expectedArchive) {throw 'Wrong SDK asset. See BUILD.md.'}
} else { $asset=(Resolve-Path -LiteralPath $FromPackage).Path }
$Zig=(Get-Command $Zig -CommandType Application).Source
if ((& $Zig version) -ne '0.14.1') {throw 'Use Zig 0.14.1.'}
if (!(Test-Path -LiteralPath $csc)) {throw '.NET Framework compiler missing.'}
$null=New-Item -Path $payload -ItemType Directory -Force
$licenses=Join-Path $out 'licenses'
$null=New-Item -Path $licenses -ItemType Directory
$archive=[IO.Compression.ZipFile]::OpenRead($asset)
function Copy-ArchiveEntry([string]$name,[string]$file,[long]$limit) {
    $entry=$archive.GetEntry($name)
    if ($null -eq $entry -or $entry.Length -gt $limit) {throw "Invalid entry $name"}
    [IO.Compression.ZipFileExtensions]::ExtractToFile($entry,$file,$false)
}
try {
    $loader=if($SdkZip){'Retail/dinput8.dll'}else{'RogueliteRetry/Payload/dinput8.dll'}
    Copy-ArchiveEntry $loader "$payload\dinput8.dll" 4000000
    if ((Get-FileHash -LiteralPath "$payload\dinput8.dll").Hash -ne $expectedLoader) {throw 'Loader SHA-256 mismatch.'}
    $prefix=if($SdkZip){''}else{'RogueliteRetry/'}
    $lic=if($SdkZip){'LICENSE'}else{'RogueliteRetry/licenses/ZKntSDK.txt'}
    Copy-ArchiveEntry $lic "$licenses\ZKntSDK.txt" 64000
    foreach($id in 'cr','directx-dxc','directx-headers','directxmath','directxtex','directxtk12','fmt','IconFontCppHeaders','imgui','imguizmo','implot','libuv','mINI','minhook','simdjson','spdlog','usockets','uwebsockets','zlib'){
        Copy-ArchiveEntry ($prefix+"licenses/$id.txt") "$licenses\$id.txt" 65536
    }
} finally {$archive.Dispose()}
function Confirm-Exit([string]$step) { if($LASTEXITCODE -ne 0){throw "$step failed ($LASTEXITCODE)"} }
Push-Location $root
try {
    $native=@('-target','x86_64-windows-gnu','-O2','-Ithird_party/minhook/include','-Ithird_party/minhook/src',
        'third_party/minhook/src/buffer.c','third_party/minhook/src/hook.c','third_party/minhook/src/trampoline.c',
        'third_party/minhook/src/hde/hde64.c','-Wno-unused-command-line-argument','-s')
    & $Zig cc -shared -DNDEBUG src/LobbyRetry.c @native -o "$dest\ZKntSdk.dll"
    Confirm-Exit 'Plugin'
    Copy-Item -LiteralPath "$dest\ZKntSdk.dll" -Destination $payload
    & $Zig cc tests/RuleTest.c @native -o "$dest\RuleTest.exe"
    Confirm-Exit 'Rule tests'
    $digest=(Get-FileHash -LiteralPath "$payload\ZKntSdk.dll").Hash
    [IO.File]::WriteAllText("$dest\BuildInfo.cs",('static class BuildInfo {internal const string Guest="'+$digest+'";}'))
    $opts=@('/nologo','/optimize+','/platform:x64','/codepage:65001','/r:System.Windows.Forms.dll',
        '/r:System.Drawing.dll',"$dest\BuildInfo.cs") + @(Get-ChildItem "$root\src\Manager\*.cs"|ForEach-Object {$_.FullName})
    & $csc /target:winexe "/out:$out\RogueliteRetry.exe" @opts
    Confirm-Exit 'Manager'
    $tests=@('SelfTest','Preview')
    if($CheckLocal){$tests+='CheckLocal'}
    foreach($test in $tests) {
        & $csc /target:exe "/main:$test" "/out:$dest\$test.exe" @opts "$root\tests\$test.cs"
        Confirm-Exit "Compile $test"
    }
    Copy-Item -LiteralPath $payload -Destination "$dest\Payload" -Recurse
    Set-Location -LiteralPath $dest
    & '.\RuleTest.exe'
    Confirm-Exit 'Rule tests'
    foreach($test in $tests) { & "$dest\$test.exe"; Confirm-Exit $test }
    Write-Output "Build complete in $dest"
    if ($Package) {
        foreach ($file in 'README.md','README.zh-TW.md','LICENSE','NOTICE.md','BUILD.md') {
            Copy-Item -LiteralPath (Join-Path $root $file) -Destination $out
        }
        $null=New-Item -ItemType Directory -Path "$out\docs"
        Copy-Item -LiteralPath "$dest\manager-en.png","$dest\manager-zh-TW.png" -Destination "$out\docs"
        $files=Get-ChildItem -LiteralPath $out -File -Recurse|Sort-Object FullName
        $lines=foreach($f in $files) {
            $relative=$f.FullName.Substring($out.Length+1).Replace('\','/')
            '{0}  {1}' -f (Get-FileHash -LiteralPath $f.FullName).Hash.ToLowerInvariant(),$relative
        }
        [IO.File]::WriteAllLines("$out\SHA256SUMS.txt",[string[]]$lines,[Text.Encoding]::ASCII)
        $zip=Join-Path $dest $filename
        [IO.Compression.ZipFile]::CreateFromDirectory($out,$zip,[IO.Compression.CompressionLevel]::Optimal,$true)
        $checksum=(Get-FileHash -LiteralPath $zip).Hash.ToLowerInvariant()
        [IO.File]::WriteAllText("$zip.sha256",$checksum+"  "+$filename+[Environment]::NewLine,[Text.Encoding]::ASCII)
        Write-Output "Package $zip"
        Write-Output "SHA256 $checksum"
    }
} finally {Pop-Location}
