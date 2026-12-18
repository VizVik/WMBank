# Dot-source this file in the PowerShell session running dotnet.
$path = Join-Path $PSScriptRoot '.env'
if (!(Test-Path $path)) {
    $bytes = New-Object byte[] 32
    [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
    (Get-Content (Join-Path $PSScriptRoot '.env.example')) -replace '^POSTGRES_PASSWORD=$', ('POSTGRES_PASSWORD=' + [Convert]::ToBase64String($bytes)) |
        Set-Content $path -Encoding ascii
}
foreach ($line in Get-Content $path) {
    if ($line -match '^(POSTGRES_(DB|USER|PASSWORD|PORT))=(.*)$') {
        [Environment]::SetEnvironmentVariable($Matches[1], $Matches[3], 'Process')
    }
}
$env:ASPNETCORE_ENVIRONMENT = 'Development'
