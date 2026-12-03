$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$repo = (Resolve-Path (Join-Path $here '../../../..')).Path
$env:APPDATA = Join-Path $here 'user-data'
$env:PYTHONIOENCODING = 'utf-8'
python -B "$here/extract.py" | Set-Content -Encoding utf8 "$here/S_11-excerpt.txt"
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
python -B "$here/survey.py" | Set-Content -Encoding utf8 "$here/survey.txt"
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
python -B "$repo/analysis/review/toolbar/disasm.py" 4d05f9:4d067a 4d678c:4d67b2 4121b0:4121c7 4d67b8:4d67c8 441744:44177d 441874:441893 443120:443140 45780f:4578a3 4596be:4596de 411951:4119e7 40d28f:40d2a9 414ae8:414af8 418c70:418c87 | Set-Content "$here/original.asm"
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
godot --headless --quit-after 120 --path "$repo/wagang-godot/game" --log-file "$here/runtime.log" --script "$here/launch.gd" -- "$here/probe.gd" "$here/S_11.json" 2>&1 | Tee-Object "$here/probe.log"
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
if (!(Select-String -Path "$here/probe.log" -Pattern '^data_transfer_race=true$' -Quiet) -or (Select-String -Path "$here/probe.log" -Pattern 'SCRIPT ERROR|^ERROR:' -Quiet)) { exit 1 }

