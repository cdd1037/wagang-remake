$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$repo = (Resolve-Path (Join-Path $here '../../../..')).Path
$env:APPDATA = Join-Path $here 'user-data'
$env:LOCALAPPDATA = $env:APPDATA
$env:PYTHONDONTWRITEBYTECODE = '1'
$env:PYTHONIOENCODING = 'utf-8'
python (Join-Path $here 'scan.py') | Tee-Object (Join-Path $here 'original-evidence.txt')
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
$log = Join-Path $here 'godot-probe.log'
godot --headless --quit-after 120 --path (Join-Path $repo 'wagang-godot/game') --log-file (Join-Path $here 'godot-runtime.log') --script (Join-Path $here 'launch.gd') -- (Join-Path $here 'probe.gd') 2>&1 | Tee-Object $log
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
if ((Select-String -Quiet -Path $log -Pattern 'SCRIPT ERROR|^ERROR:') -or !(Select-String -Quiet -Path $log -Pattern '^battle_probe: PASS$')) { exit 1 }
