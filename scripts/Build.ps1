param([ValidateSet('Debug', 'Release')][string]$Configuration = 'Debug', [switch]$Restore)
. "$PSScriptRoot/Common.ps1"
$projects = @(
    'src/ProjectLauncher/ProjectLauncher.csproj'
    'tests/ProjectLauncher.Tests/ProjectLauncher.Tests.csproj'
    'tools/WindowsProbe/WindowsProbe.csproj'
)
Push-Location $ProjectRoot
try {
    foreach ($project in $projects) {
        if ($Restore) { Invoke-Checked $Dotnet @('restore', $project, '--locked-mode') }
        Invoke-Checked $Dotnet @('build', $project, '--no-restore', '-c', $Configuration)
    }
}
finally { Pop-Location }
