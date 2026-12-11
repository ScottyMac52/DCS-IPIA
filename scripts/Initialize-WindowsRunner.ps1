# Bootstrap with Windows PowerShell: PowerShell 7 may not be on the service PATH.
$ErrorActionPreference = 'Stop'
$powerShell = Join-Path $env:ProgramFiles 'PowerShell\7\pwsh.exe'
if (-not (Test-Path -LiteralPath $powerShell)) {
    $command = Get-Command pwsh.exe -ErrorAction SilentlyContinue
    if ($command) { $powerShell = $command.Source }
}
if (-not (Test-Path -LiteralPath $powerShell)) {
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    $release = Invoke-RestMethod 'https://api.github.com/repos/PowerShell/PowerShell/releases/latest'
    $asset = $release.assets | Where-Object name -Match '-win-x64\.zip$' | Select-Object -First 1
    if (-not $asset -or $asset.digest -notmatch '^sha256:([a-fA-F0-9]{64})$') {
        throw 'Official PowerShell x64 ZIP and SHA256 digest are required.'
    }
    $expectedHash = $Matches[1]
    $directory = Join-Path $env:RUNNER_TOOL_CACHE ("PowerShell\" + $release.tag_name + '\x64')
    $powerShell = Join-Path $directory 'pwsh.exe'
    if (-not (Test-Path -LiteralPath $powerShell)) {
        $archive = Join-Path $env:RUNNER_TEMP $asset.name
        Invoke-WebRequest $asset.browser_download_url -OutFile $archive -UseBasicParsing
        if ((Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash -ne $expectedHash) {
            throw 'PowerShell download checksum mismatch.'
        }
        New-Item -ItemType Directory -Path $directory -Force | Out-Null
        Expand-Archive -LiteralPath $archive -DestinationPath $directory -Force
    }
}
& $powerShell -NoLogo -NoProfile -Command '$PSVersionTable.PSVersion.ToString()'
if ($LASTEXITCODE -ne 0) { throw 'PowerShell 7 cannot run under the runner service account.' }
Split-Path -Parent $powerShell | Out-File $env:GITHUB_PATH -Encoding utf8 -Append
# setup-python launches Windows PowerShell children without an explicit execution policy.
# Set only the job's inherited process policy; do not change machine/user policy.
'PSExecutionPolicyPreference=RemoteSigned' | Out-File $env:GITHUB_ENV -Encoding utf8 -Append
$dotnetDirectory = Join-Path $env:RUNNER_TEMP 'dotnet'
New-Item -ItemType Directory -Path $dotnetDirectory -Force | Out-Null
"DOTNET_INSTALL_DIR=$dotnetDirectory" | Out-File $env:GITHUB_ENV -Encoding utf8 -Append
