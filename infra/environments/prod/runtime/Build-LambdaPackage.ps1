[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [ValidatePattern("^[0-9A-Za-z][0-9A-Za-z._-]{0,63}$")]
    [string]$Version
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../../../..")).Path
$project = Join-Path $repoRoot "src/Foton.Lambda/Foton.Lambda.csproj"
$publishDirectory = Join-Path $repoRoot "generated/lambda/$Version/publish"
$package = Join-Path $repoRoot "generated/foton-lambda-$Version.zip"

if (Test-Path -LiteralPath $publishDirectory) {
    throw "Diretório imutável já existe: $publishDirectory. Escolha outra versão."
}

if (Test-Path -LiteralPath $package) {
    throw "Pacote imutável já existe: $package. Escolha outra versão."
}

$workspaceDotnet = Join-Path (Split-Path -Parent $repoRoot) ".tools/dotnet/dotnet.exe"
$dotnet = if (Test-Path -LiteralPath $workspaceDotnet) {
    $workspaceDotnet
}
else {
    (Get-Command dotnet -ErrorAction Stop).Source
}

& $dotnet publish $project -c Release -o $publishDirectory
if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish falhou com exit code $LASTEXITCODE."
}

Compress-Archive -Path (Join-Path $publishDirectory "*") -DestinationPath $package

$sha256 = [System.Security.Cryptography.SHA256]::Create()
try {
    $packageHash = $sha256.ComputeHash([System.IO.File]::ReadAllBytes($package))
}
finally {
    $sha256.Dispose()
}

$base64Hash = [Convert]::ToBase64String($packageHash)
$relativePackage = "../../../../generated/foton-lambda-$Version.zip"

Write-Output "Pacote criado: $package"
Write-Output "lambda_package_path = `"$relativePackage`""
Write-Output "lambda_source_code_hash = `"$base64Hash`""
