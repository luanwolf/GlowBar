# Testa e compila. Saida: bin\Release\net48\GlowBar.exe
# Precisa do SDK .NET 8: o do PATH ou o instalado so para o usuario (dotnet-install.ps1 em %LOCALAPPDATA%\Microsoft\dotnet).
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$dotnet = (Get-Command dotnet -ErrorAction SilentlyContinue).Source
if (-not $dotnet) { $dotnet = "$env:LOCALAPPDATA\Microsoft\dotnet\dotnet.exe" }
if (-not (Test-Path $dotnet)) { throw 'SDK .NET nao encontrado. Instale com https://dot.net/v1/dotnet-install.ps1 -Channel 8.0' }
$env:DOTNET_CLI_TELEMETRY_OPTOUT = 1

& $dotnet run --project tests -c Release
if ($LASTEXITCODE) { throw 'Autoteste falhou' }
& $dotnet build GlowBar.csproj -c Release --nologo -v q
if ($LASTEXITCODE) { throw 'Falha ao compilar' }
Get-Item bin\Release\net48\GlowBar.exe | Select-Object FullName, Length
