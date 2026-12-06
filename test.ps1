Push-Location -LiteralPath $PSScriptRoot
try {
    dotnet run --project tests/Wagang.Tests.csproj -- @args
    exit $LASTEXITCODE
} finally {
    Pop-Location
}
