# Dot-source this file in the PowerShell session running dotnet.
$path = Join-Path $PSScriptRoot '.env'
if (!(Test-Path $path)) {
    $bytes = New-Object byte[] 32
    [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
    (Get-Content (Join-Path $PSScriptRoot '.env.example')) -replace '^POSTGRES_PASSWORD=$', ('POSTGRES_PASSWORD=' + [Convert]::ToBase64String($bytes)) |
        Set-Content $path -Encoding ascii
}
# Keep parsed values in a child scope and only import known settings.
& {
    foreach ($line in Get-Content -LiteralPath $path) {
        if ($line -cnotmatch '^(POSTGRES_(?:DB|USER|PASSWORD|PORT)|GROQ_API_KEY|AI__Provider|AI__ModelId)=(.*)$') {
            continue
        }
        $name = $Matches[1]
        $value = $Matches[2]
        if ($value.Length -gt 0 -and $null -eq [Environment]::GetEnvironmentVariable($name, 'Process')) {
            [Environment]::SetEnvironmentVariable($name, $value, 'Process')
        }
    }
}
$env:ASPNETCORE_ENVIRONMENT = 'Development'
