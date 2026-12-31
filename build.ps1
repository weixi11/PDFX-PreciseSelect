param([string]$EditorDirectory, [string]$InteropSource, [switch]$HostTests, [switch]$Tests)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
if (!$EditorDirectory) { $EditorDirectory='../App/PDF-XChange/PDF Editor' }
$framework="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$coreFile=@('PXCEditorCore.x64.dll','PDFXEditCore.x64.dll') | Where-Object { Test-Path -LiteralPath "$EditorDirectory/$_" } | Select-Object -First 1
if(!$coreFile){throw 'Editor core DLL not found. Select the x64 editor directory.'}
$core=(Resolve-Path -LiteralPath "$EditorDirectory/$coreFile").Path
if($HostTests){$out="$PSScriptRoot\obj\probe"}else{$out="$PSScriptRoot\dist"}
$interop="$out\PreciseSelect\Interop"
New-Item -Type Directory -Path obj,$interop -Force | Out-Null
function Invoke-Compiler {
    & "$framework\csc.exe" /utf8output /nologo /codepage:65001 /platform:x64 /optimize+ @args
    if($LASTEXITCODE){ throw 'Compilation failed' }
}
if($InteropSource){
    Copy-Item -LiteralPath (Resolve-Path -LiteralPath $InteropSource).Path -Destination "$interop\PreciseSelect.Interop.dll" -Force
}else{
    Invoke-Compiler /out:obj\Extract.exe tools\Interop.cs
    & .\obj\Extract.exe $core $interop
    if($LASTEXITCODE){throw 'SDK import failed'}
}
Invoke-Compiler /target:winexe /out:obj\UpdateWorker.exe /r:System.IO.Compression.dll /r:System.Windows.Forms.dll tools\UpdateWorker.cs src\UpdatePackage.cs
$sources=@(Get-ChildItem src -Filter *.cs | ForEach-Object FullName)
if($HostTests){$sources+=@('/define:HOSTTEST','tests\HostTests.cs')}
$refs=@('/resource:obj\UpdateWorker.exe,UpdateWorker.exe','/r:System.IO.Compression.dll','/r:System.Web.Extensions.dll',"/r:$interop\PreciseSelect.Interop.dll",'/r:System.Windows.Forms.dll','/r:System.Drawing.dll' )

Invoke-Compiler /target:library "/out:$out\PreciseSelect.Core.dll" @refs @sources
& "$framework\ilasm.exe" /nologo /quiet /dll /x64 /PE64 "/output:$out\PreciseSelect.pvp" tools\Bootstrap.il
if($LASTEXITCODE){throw 'Bootstrap failed'}

if($Tests){
    Copy-Item -LiteralPath "$interop\PreciseSelect.Interop.dll" -Destination obj -Force
    Invoke-Compiler /target:exe /out:obj\NativeTests.exe @refs @sources tests\Native.cs
    & .\obj\NativeTests.exe
    if($LASTEXITCODE){throw 'Native tests failed'}
    Invoke-Compiler /target:exe /out:obj\UpdateTests.exe @refs @sources tests\UpdateTests.cs
    & .\obj\UpdateTests.exe
    if($LASTEXITCODE){throw 'Update tests failed'}
    Invoke-Compiler /target:exe /out:obj\HotkeyTests.exe @refs @sources tests\HotkeyTests.cs
    & .\obj\HotkeyTests.exe
    if($LASTEXITCODE){throw 'Hotkey tests failed'}
    Invoke-Compiler /target:exe /out:obj\HotkeySettingsTests.exe @refs @sources tests\HotkeySettingsTests.cs
    & .\obj\HotkeySettingsTests.exe
    if($LASTEXITCODE){throw 'Hotkey settings tests failed'}
    Invoke-Compiler /target:exe /out:obj\PolygonTests.exe @refs @sources tests\PolygonTests.cs
    & .\obj\PolygonTests.exe
    if($LASTEXITCODE){throw 'Polygon tests failed'}

}
