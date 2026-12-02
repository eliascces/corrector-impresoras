# Compila el .exe portable en dist\CorrectorImpresoras.exe
$ErrorActionPreference = 'Stop'
$raiz = Split-Path -Parent $MyInvocation.MyCommand.Path
dotnet build "$raiz\src\CorrectorImpresoras\CorrectorImpresoras.csproj" -c Release -nologo
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
New-Item -ItemType Directory -Force "$raiz\dist" | Out-Null
Copy-Item "$raiz\src\CorrectorImpresoras\bin\Release\net48\CorrectorImpresoras.exe" "$raiz\dist\" -Force
Copy-Item "$raiz\src\CorrectorImpresoras\bin\Release\net48\CorrectorImpresoras.exe.config" "$raiz\dist\" -Force
Write-Host "Listo: $raiz\dist\CorrectorImpresoras.exe"
