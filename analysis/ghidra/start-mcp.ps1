# Starts the Wagang Mecha Ghidra HTTP server in the foreground. Stop with Ctrl+C.
[CmdletBinding()]
param(
    [string]$GhidraPath = 'C:\home\app\ghidra_12.2_PUBLIC',
    [string]$JavaPath = 'C:\home\bin\jdk-25.0.2'
)

$ErrorActionPreference = 'Stop'
$configPath = Join-Path $PSScriptRoot '../../.codex/config.toml'
$projectPath = Join-Path $PSScriptRoot 'project/Wagang.gpr'
$mechaScripts = Join-Path $PSScriptRoot '.work/mecha_ghidra/.venv/Scripts'
$pythonPath = Join-Path $mechaScripts 'python.exe'
$serverPath = Join-Path $mechaScripts 'mecha_ghidra.exe'

foreach ($file in @($configPath, $projectPath, $pythonPath, $serverPath,
                    (Join-Path $JavaPath 'bin/java.exe'), (Join-Path $GhidraPath 'ghidraRun.bat'))) {
    if (-not (Test-Path -LiteralPath $file -PathType Leaf)) {
        throw "Required file not found: $file"
    }
}

$authToken = @'
import sys
import tomllib

with open(sys.argv[1], 'rb') as config:
    server = tomllib.load(config)['mcp_servers']['mecha_ghidra']
headers = {name.lower(): value for name, value in server.get('http_headers', {}).items()}
scheme, _, token = headers.get('authorization', '').partition(' ')
if scheme.lower() != 'bearer' or not token.strip():
    sys.exit('The Codex Mecha Ghidra config needs an Authorization Bearer header.')
print(token.strip())
'@ | & $pythonPath - $configPath
if ($LASTEXITCODE -ne 0 -or -not $authToken) {
    throw 'Could not read the Mecha Ghidra bearer token from the Codex config.'
}

$previousJavaHome = $env:JAVA_HOME
$previousToken = $env:WAGANG_MECHA_MCP_TOKEN
try {
    $env:JAVA_HOME = $JavaPath
    $env:WAGANG_MECHA_MCP_TOKEN = $authToken
    & $serverPath --backend headless --ghidra-path $GhidraPath --project-location $projectPath `
        --transport http --host 127.0.0.1 --port 8788 --path /mcp --auth-token-env WAGANG_MECHA_MCP_TOKEN
    if ($LASTEXITCODE -ne 0) {
        throw "Mecha Ghidra exited with code $LASTEXITCODE."
    }
} finally {
    $env:JAVA_HOME = $previousJavaHome
    $env:WAGANG_MECHA_MCP_TOKEN = $previousToken
}
