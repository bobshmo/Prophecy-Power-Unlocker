param([Parameter(Mandatory=$true)][string]$AdlxSdkRoot)
$ErrorActionPreference='Stop'
$root=(Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$expected=(Get-Content (Join-Path $PSScriptRoot 'ADLX-REVISION.txt') -Raw).Trim()
$actual=(& git -C $AdlxSdkRoot rev-parse HEAD).Trim()
if($LASTEXITCODE -ne 0 -or $actual -ne $expected){throw "Use AMD ADLX SDK revision $expected."}
$vswhere=Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Microsoft Visual Studio/Installer/vswhere.exe'
$vs=& $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if(!$vs){throw 'Install Visual Studio C++ build tools.'}
$compilerSetup=Join-Path $vs 'VC/Auxiliary/Build/vcvars64.bat'
$source=Join-Path $PSScriptRoot 'main.cpp'
$sdk=(Resolve-Path $AdlxSdkRoot).Path
$output=Join-Path $root 'lib/AmdIgpuBridge.exe'
$objects=Join-Path $root 'artifacts/native-amd'
New-Item -ItemType Directory -Force $objects | Out-Null
$command='call "'+$compilerSetup+'" >nul && cl /nologo /EHsc /std:c++17 /MT /I"'+$sdk+'" "'+$source+'" "'+$sdk+'\SDK\ADLXHelper\Windows\Cpp\ADLXHelper.cpp" "'+$sdk+'\SDK\Platform\Windows\WinAPIs.cpp" /Fe:"'+$output+'"'
Push-Location $objects
try {
 & cmd.exe /d /s /c $command
 if($LASTEXITCODE -ne 0){throw 'AMD native bridge build failed.'}
} finally {Pop-Location}
