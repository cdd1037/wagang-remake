$ErrorActionPreference = 'Stop'
$env:PYTHONDONTWRITEBYTECODE = '1'
$disasm = Join-Path $PSScriptRoot '../../toolbar/disasm.py'
$ranges = @(
    '4143c2:41468d', '4146ae:4146d5', '45991b:459d8b', '40c14f:40c28c', '40917e:409191', '427037:427049',
    '416319:4166eb', '412dd6:413010', '4429f9:442abb', '407d78:407fe7', '44cc85:44d100',
    '409600:409615', '40dad3:40dafb', '41a190:41a2c0', '418d80:418d90', '409500:409514',
    '40c6ea:40c72a', '40c74c:40c76e', '40c76e:40c7a9',
    '45602b:4560f0', '4560f0:456140', '4061fc:406398', '406710:40672b', '42532d:42534a',
    '44f960:44f974', '455fdf:455ffd', '45f650:45f665', '43ad79:43ad88'
)
python $disasm @ranges | Set-Content (Join-Path $PSScriptRoot 'original.asm')
exit $LASTEXITCODE
