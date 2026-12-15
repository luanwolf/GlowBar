# Testa, compila e publica a versao do <Version> do GlowBar.csproj. Os apps instalados se atualizam por ela.
#   .\release.ps1 notas.md
param([Parameter(Mandatory)][string]$NotesFile)
$ErrorActionPreference = 'Stop'
$notes = (Resolve-Path $NotesFile).Path
Set-Location $PSScriptRoot
# a tag nasce no commit do GitHub: o que esta so aqui nao entraria na release
if (git status --porcelain) { throw 'Ha mudancas sem commit' }
if (git log '@{u}..' --oneline) { throw 'Ha commits sem push' }

.\build.ps1
$exe = 'bin\Release\net48\GlowBar.exe'
$version = (Get-Item $exe).VersionInfo.ProductVersion
New-Item -ItemType Directory -Force dist | Out-Null
# o atualizador baixa o .zip da ultima release, confere o SHA-256 que o GitHub publica e tira o GlowBar.exe de dentro
Compress-Archive -Force -Path $exe -DestinationPath dist\GlowBar.zip
gh release create "v$version" dist\GlowBar.zip --title "GlowBar $version" --notes-file $notes
if ($LASTEXITCODE) { throw 'gh release falhou' }
