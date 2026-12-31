param([string]$InteropSource)
$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)
$base=(Resolve-Path 'obj/host').Path
$exeName=@('PXCEditor.exe','PDFXEdit.exe') | Where-Object { Test-Path -LiteralPath (Join-Path $base $_) } | Select-Object -First 1
if(!$exeName){throw 'Editor executable not found in obj/host.'}
$exe=Join-Path $base $exeName
if(Get-Process PXCEditor -ErrorAction SilentlyContinue){throw 'Close all editors before testing.'}
if($InteropSource){
    & .\build.ps1 -HostTests -EditorDirectory $base -InteropSource $InteropSource
}else{
    & .\build.ps1 -HostTests -EditorDirectory $base
}
python tests/fixture.py
if($LASTEXITCODE){throw 'Fixture failed'}
Copy-Item -Path obj/probe/* -Destination "$base\Plugins.x64" -Recurse -Force
$env:PRECISESELECT_DATA_DIR="$pwd\obj\smoke-$([DateTime]::Now.Ticks)"
$isolated=$env:PRECISESELECT_DATA_DIR
$env:CLICKCIRCLE_DATA_DIR="$isolated\cc"
$env:AIANNOTATION_DATA_DIR="$isolated\ai"
$env:PIPETRACE_DATA_DIR="$isolated\PIPETRACE"
$env:PIPESPLIT_DATA_DIR="$isolated\PIPESPLIT"
$env:PRECISESELECT_FIXTURE="$pwd\obj\select-fixture.pdf"
$log="$env:PRECISESELECT_DATA_DIR\logs\plugin.log"
$proc=Start-Process -FilePath $exe -WorkingDirectory $base -ArgumentList ('"'+$env:PRECISESELECT_FIXTURE+'"') -WindowStyle Hidden -PassThru
try{
  $end=(Get-Date).AddSeconds(17)
  do{
    Start-Sleep -Milliseconds 350
    if(Test-Path $log){$lines=Get-Content -LiteralPath $log -Encoding UTF8}
  }while((Get-Date) -lt $end -and !$proc.HasExited -and !($lines -match 'END OK|FAILED'))
  $lines
  if(!($lines -match 'END OK')){throw 'Test failed'}
}finally{
  $proc.Refresh()
  if(!$proc.HasExited -and $proc.Path -eq $exe -and $proc.MainWindowTitle -like 'select-fixture*'){
    if(!$proc.CloseMainWindow() -or !$proc.WaitForExit(5000)){throw 'Check isolated editor.'}
  }
}
