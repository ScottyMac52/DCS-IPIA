#Requires -Version 7.0
# Keep the compiler in the runner's tool cache instead of an interactive user's profile.
$ErrorActionPreference = 'Stop'
$version = '6.7.4'
$directory = Join-Path $env:RUNNER_TOOL_CACHE "InnoSetup/$version"
$compiler = Join-Path $directory 'ISCC.exe'
if (-not (Test-Path -LiteralPath $compiler)) {
    $installer = Join-Path $env:RUNNER_TEMP "innosetup-$version.exe"
    $url = "https://github.com/jrsoftware/issrc/releases/download/is-6_7_4/innosetup-$version.exe"
    Invoke-WebRequest -Uri $url -OutFile $installer
    $signature = Get-AuthenticodeSignature -LiteralPath $installer
    if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notmatch 'Pyrsys B\.V\.') {
        throw 'Inno Setup download must have a valid signature from Pyrsys B.V.'
    }
    $arguments = @('/PORTABLE=1', '/CURRENTUSER', '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/SP-',
        '/NOICONS', '/TASKS=', "/DIR=`"$directory`"")
    $process = Start-Process -FilePath $installer -ArgumentList $arguments -WindowStyle Hidden -PassThru
    if (-not $process.WaitForExit(120000)) {
        $process.Kill()
        throw 'Portable Inno Setup installation timed out.'
    }
    if ($process.ExitCode -ne 0 -or -not (Test-Path -LiteralPath $compiler)) {
        throw "Portable Inno Setup installation failed: $($process.ExitCode)"
    }
}
"INNO_SETUP_COMPILER=$compiler" | Out-File $env:GITHUB_ENV -Encoding utf8 -Append
Write-Output "Release compiler: $compiler"
