# R7: verificación real de los proveedores de recursos (requiere conexión). No forma parte de Test.ps1.
# Busca y descarga de verdad en los proveedores sin clave (MusicBrainz, Cover Art Archive, Wikimedia Commons) y
# comprueba que los que necesitan credenciales (SteamGridDB, Discogs, ScreenScraper) las piden.
. "$PSScriptRoot/Common.ps1"
& "$PSScriptRoot/Build.ps1"
Push-Location $ProjectRoot
try {
    Invoke-Checked $Dotnet @('test', 'tests/ProjectLauncher.Tests/ProjectLauncher.Tests.csproj', '--no-build', '--filter', 'Category=Live',
        '--results-directory', $BuildRoot, '--logger', 'trx;LogFilePrefix=providers-live')
    Write-Host 'Verificación real de los proveedores correcta.'
}
finally { Pop-Location }
