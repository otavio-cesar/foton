[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [ValidateSet(
        "init",
        "show-state",
        "plan-destroy",
        "apply-destroy",
        "plan-create",
        "apply-create"
    )]
    [string]$Action,

    [ValidateSet("ecs", "lambda")]
    [string]$RuntimeKind,

    [string]$VarFile,

    [string]$PlanFile,

    [string]$BackendConfig = "backend.hcl",

    [string]$TerraformExecutable = "terraform",

    [string]$FoundationDirectory = "../foundation"
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"
Set-Location -LiteralPath $PSScriptRoot

function Assert-CleanTerraformEnvironment {
    $forbiddenVariables = @(
        Get-ChildItem Env: |
            Where-Object {
                $_.Name -eq "TF_WORKSPACE" -or
                $_.Name -eq "TF_CLI_ARGS" -or
                $_.Name.StartsWith("TF_CLI_ARGS_", [System.StringComparison]::Ordinal)
            }
    )

    if ($forbiddenVariables.Count -gt 0) {
        throw "Remova variáveis que alteram implicitamente o Terraform: $($forbiddenVariables.Name -join ', ')."
    }
}

function Invoke-Terraform {
    param(
        [Parameter(Mandatory = $true)]
        [string[]]$TerraformArguments
    )

    & $TerraformExecutable @TerraformArguments
    if ($LASTEXITCODE -ne 0) {
        throw "terraform $($TerraformArguments -join ' ') falhou com exit code $LASTEXITCODE."
    }
}

function Get-TerraformLines {
    param(
        [Parameter(Mandatory = $true)]
        [string[]]$TerraformArguments
    )

    $result = @(& $TerraformExecutable @TerraformArguments)
    if ($LASTEXITCODE -ne 0) {
        throw "terraform $($TerraformArguments -join ' ') falhou com exit code $LASTEXITCODE."
    }

    return @($result | ForEach-Object { "$_" })
}

function Initialize-Runtime {
    if (-not (Test-Path -LiteralPath $BackendConfig -PathType Leaf)) {
        throw "Backend config não encontrado: $BackendConfig."
    }

    $backendText = Get-Content -LiteralPath $BackendConfig -Raw
    $expectedBackendValues = [ordered]@{
        bucket = "foton-ev-prod-us-tfstate-045444243386"
        key    = "foton-ev/prod/us-runtime/terraform.tfstate"
        region = "us-east-1"
    }

    foreach ($entry in $expectedBackendValues.GetEnumerator()) {
        $pattern = "(?m)^\s*$([regex]::Escape($entry.Key))\s*=\s*`"$([regex]::Escape($entry.Value))`"\s*$"
        if ($backendText -notmatch $pattern) {
            throw "Backend inesperado: $($entry.Key) precisa ser '$($entry.Value)'."
        }
    }

    if ($backendText -notmatch "(?m)^\s*use_lockfile\s*=\s*true\s*$") {
        throw "Backend inesperado: use_lockfile precisa ser true."
    }

    Invoke-Terraform @(
        "init",
        "-backend-config=$BackendConfig",
        "-reconfigure"
    )

    $workspaceLines = @(Get-TerraformLines @("workspace", "show"))
    $workspace = ($workspaceLines -join "`n").Trim()
    if ($workspace -ne "default") {
        throw "Workspace inesperado: '$workspace'. Produção usa somente o workspace default."
    }
}

function Assert-FoundationMaintenance {
    $foundationPath = (Resolve-Path -LiteralPath $FoundationDirectory).Path
    $modeLines = @(
        Get-TerraformLines @(
            "-chdir=$foundationPath",
            "output",
            "-raw",
            "api_mode"
        )
    )
    $mode = ($modeLines -join "`n").Trim()

    if ($mode -ne "maintenance") {
        throw "A foundation precisa estar em maintenance; state atual: '$mode'."
    }
}

function Get-RuntimeState {
    return @(Get-TerraformLines @("state", "list"))
}

function Get-StateRuntimeKind {
    $kindLines = @(Get-TerraformLines @("output", "-raw", "runtime_kind"))
    return ($kindLines -join "`n").Trim()
}

function Assert-RequiredTransitionArguments {
    if ([string]::IsNullOrWhiteSpace($RuntimeKind)) {
        throw "Informe -RuntimeKind ecs ou lambda."
    }

    if ([string]::IsNullOrWhiteSpace($VarFile) -or
        -not (Test-Path -LiteralPath $VarFile -PathType Leaf)) {
        throw "Var-file não encontrado: '$VarFile'."
    }

    if ([string]::IsNullOrWhiteSpace($PlanFile)) {
        throw "Informe -PlanFile com um arquivo .tfplan."
    }
}

function Assert-StateMatchesRuntime {
    param(
        [Parameter(Mandatory = $true)]
        [string[]]$StateAddresses
    )

    if ($StateAddresses.Count -eq 0) {
        throw "O state está vazio; não existe runtime para destruir."
    }

    $stateRuntimeKind = Get-StateRuntimeKind
    if ($stateRuntimeKind -ne $RuntimeKind) {
        throw "O state contém '$stateRuntimeKind', mas a operação solicitou '$RuntimeKind'."
    }

    $expectedPrefix = "module.$RuntimeKind[`"active`"]."
    $unexpectedAddresses = @(
        $StateAddresses |
            Where-Object {
                $_ -ne "data.terraform_remote_state.runtime_guard" -and
                -not $_.StartsWith($expectedPrefix, [System.StringComparison]::Ordinal)
            }
    )

    if ($unexpectedAddresses.Count -gt 0) {
        throw "O state contém endereços fora do módulo ${RuntimeKind}: $($unexpectedAddresses -join ', ')."
    }
}

function Get-PlanJson {
    if (-not (Test-Path -LiteralPath $PlanFile -PathType Leaf)) {
        throw "Plano não encontrado: '$PlanFile'."
    }

    $jsonLines = @(Get-TerraformLines @("show", "-json", $PlanFile))
    return (($jsonLines -join "`n") | ConvertFrom-Json)
}

function Get-PlanManifestPath {
    return "$PlanFile.guard.json"
}

function Write-PlanManifest {
    param(
        [Parameter(Mandatory = $true)]
        [ValidateSet("create", "destroy")]
        [string]$Mode
    )

    $manifest = [ordered]@{
        schema_version = 1
        mode           = $Mode
        runtime_kind   = $RuntimeKind
        plan_sha256    = (Get-FileHash -LiteralPath $PlanFile -Algorithm SHA256).Hash.ToLowerInvariant()
        state_bucket   = "foton-ev-prod-us-tfstate-045444243386"
        state_key      = "foton-ev/prod/us-runtime/terraform.tfstate"
        workspace      = "default"
    }

    $manifest |
        ConvertTo-Json |
        Set-Content -LiteralPath (Get-PlanManifestPath) -Encoding utf8
}

function Assert-PlanManifest {
    param(
        [Parameter(Mandatory = $true)]
        [ValidateSet("create", "destroy")]
        [string]$Mode
    )

    $manifestPath = Get-PlanManifestPath
    if (-not (Test-Path -LiteralPath $manifestPath -PathType Leaf)) {
        throw "Manifesto do plano não encontrado: '$manifestPath'. Gere o plano com este wrapper."
    }

    $manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
    $actualHash = (Get-FileHash -LiteralPath $PlanFile -Algorithm SHA256).Hash.ToLowerInvariant()

    if ($manifest.schema_version -ne 1 -or
        $manifest.mode -ne $Mode -or
        $manifest.runtime_kind -ne $RuntimeKind -or
        $manifest.plan_sha256 -ne $actualHash -or
        $manifest.state_bucket -ne "foton-ev-prod-us-tfstate-045444243386" -or
        $manifest.state_key -ne "foton-ev/prod/us-runtime/terraform.tfstate" -or
        $manifest.workspace -ne "default") {
        throw "O plano não corresponde ao manifesto seguro gerado pelo wrapper."
    }
}

function Assert-DestroyOnlyPlan {
    $plan = Get-PlanJson

    if ($plan.errored -or -not $plan.complete -or -not $plan.applyable) {
        throw "O plano de destroy está incompleto, contém erros ou não é aplicável."
    }

    $forbidden = @()

    foreach ($resourceChange in @($plan.resource_changes)) {
        $actions = @($resourceChange.change.actions)
        if (@($actions | Where-Object { $_ -notin @("delete", "no-op", "read") }).Count -gt 0) {
            $forbidden += "$($resourceChange.address):$($actions -join '+')"
        }
    }

    if ($forbidden.Count -gt 0) {
        throw "O plano de destroy contém ações não permitidas: $($forbidden -join ', ')."
    }
}

function Assert-CreateOnlyPlan {
    $plan = Get-PlanJson

    if ($plan.errored -or -not $plan.complete -or -not $plan.applyable) {
        throw "O plano de criação está incompleto, contém erros ou não é aplicável."
    }

    $plannedKind = $plan.planned_values.outputs.runtime_kind.value

    if ($plannedKind -ne $RuntimeKind) {
        throw "O plano seleciona '$plannedKind', mas a operação solicitou '$RuntimeKind'."
    }

    $expectedPrefix = "module.$RuntimeKind[`"active`"]."
    $forbidden = @()

    foreach ($resourceChange in @($plan.resource_changes)) {
        $actions = @($resourceChange.change.actions)
        $hasDestructiveAction = @($actions | Where-Object { $_ -in @("delete", "update") }).Count -gt 0
        $hasUnexpectedAddress = (
            $resourceChange.address -ne "data.terraform_remote_state.runtime_guard" -and
            -not $resourceChange.address.StartsWith(
                $expectedPrefix,
                [System.StringComparison]::Ordinal
            )
        )

        if ($hasDestructiveAction -or $hasUnexpectedAddress) {
            $forbidden += "$($resourceChange.address):$($actions -join '+')"
        }
    }

    if ($forbidden.Count -gt 0) {
        throw "O plano de criação contém endereço ou ação não permitida: $($forbidden -join ', ')."
    }
}

Assert-CleanTerraformEnvironment

switch ($Action) {
    "init" {
        Initialize-Runtime
    }

    "show-state" {
        Initialize-Runtime
        $state = @(Get-RuntimeState)
        if ($state.Count -eq 0) {
            Write-Output "State de runtime vazio."
        }
        else {
            Write-Output "Runtime no state: $(Get-StateRuntimeKind)"
            $state
        }
    }

    "plan-destroy" {
        Assert-RequiredTransitionArguments
        Initialize-Runtime
        Assert-FoundationMaintenance
        Assert-StateMatchesRuntime @(Get-RuntimeState)
        Invoke-Terraform @("validate")
        Invoke-Terraform @(
            "plan",
            "-destroy",
            "-var-file=$VarFile",
            "-out=$PlanFile"
        )
        Assert-DestroyOnlyPlan
        Write-PlanManifest -Mode "destroy"
        Invoke-Terraform @("show", $PlanFile)
    }

    "apply-destroy" {
        Assert-RequiredTransitionArguments
        Initialize-Runtime
        Assert-FoundationMaintenance
        Assert-StateMatchesRuntime @(Get-RuntimeState)
        Assert-PlanManifest -Mode "destroy"
        Assert-DestroyOnlyPlan
        Invoke-Terraform @("apply", $PlanFile)

        $remainingState = @(Get-RuntimeState)
        if ($remainingState.Count -ne 0) {
            throw "O destroy terminou, mas o state ainda contém: $($remainingState -join ', ')."
        }

        Initialize-Runtime
        Write-Output "Destroy concluído, state vazio e backend reinicializado."
    }

    "plan-create" {
        Assert-RequiredTransitionArguments
        Initialize-Runtime
        Assert-FoundationMaintenance
        $state = @(Get-RuntimeState)
        if ($state.Count -ne 0) {
            throw "A criação foi bloqueada porque o state não está vazio: $($state -join ', ')."
        }

        Invoke-Terraform @("validate")
        Invoke-Terraform @(
            "plan",
            "-var-file=$VarFile",
            "-out=$PlanFile"
        )
        Assert-CreateOnlyPlan
        Write-PlanManifest -Mode "create"
        Invoke-Terraform @("show", $PlanFile)
    }

    "apply-create" {
        Assert-RequiredTransitionArguments
        Initialize-Runtime
        Assert-FoundationMaintenance
        $state = @(Get-RuntimeState)
        if ($state.Count -ne 0) {
            throw "A criação foi bloqueada porque o state não está vazio: $($state -join ', ')."
        }

        Assert-PlanManifest -Mode "create"
        Assert-CreateOnlyPlan
        Invoke-Terraform @("apply", $PlanFile)
        Assert-StateMatchesRuntime @(Get-RuntimeState)
        Write-Output "Runtime $RuntimeKind criado. Valide a origem antes de reativar a foundation."
    }
}
