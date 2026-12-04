Set-StrictMode -Version Latest

function Get-LocalBuildProperties {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)]
        [string] $RepoRoot
    )

    $propsPath = Join-Path ([System.IO.Path]::GetFullPath($RepoRoot)) 'LocalBuildProperties.props'
    $managedDir = ''
    $modsDir = ''

    if (Test-Path -LiteralPath $propsPath -PathType Leaf) {
        [xml] $xml = Get-Content -LiteralPath $propsPath -Raw
        $managedNode = $xml.SelectSingleNode('//*[local-name()="HKManagedDir"]')
        if ($null -ne $managedNode) {
            $managedDir = [string]$managedNode.InnerText
            if ($managedDir) { $managedDir = $managedDir.Trim() }
        }
        $modsNode = $xml.SelectSingleNode('//*[local-name()="HKModsDir"]')
        if ($null -ne $modsNode) {
            $modsDir = [string]$modsNode.InnerText
            if ($modsDir) { $modsDir = $modsDir.Trim() }
        }
    }

    [pscustomobject]@{
        PropsPath  = $propsPath
        Exists     = (Test-Path -LiteralPath $propsPath -PathType Leaf)
        ManagedDir = $managedDir
        ModsDir    = $modsDir
    }
}

function Resolve-HKManagedDir {
    [CmdletBinding()]
    param(
        [string] $ExplicitPath = '',

        [Parameter(Mandatory)]
        [string] $RepoRoot
    )

    if (-not [string]::IsNullOrWhiteSpace($ExplicitPath)) {
        return [System.IO.Path]::GetFullPath($ExplicitPath)
    }

    if (-not [string]::IsNullOrWhiteSpace($env:HKTAS_MANAGED_DIR)) {
        return [System.IO.Path]::GetFullPath($env:HKTAS_MANAGED_DIR)
    }

    $props = Get-LocalBuildProperties -RepoRoot $RepoRoot
    if (-not [string]::IsNullOrWhiteSpace($props.ManagedDir)) {
        return [System.IO.Path]::GetFullPath($props.ManagedDir)
    }

    throw "Hollow Knight Managed directory was not specified. Pass it explicitly, set HKTAS_MANAGED_DIR, or configure HKManagedDir in LocalBuildProperties.props."
}

function Resolve-HKModsDir {
    [CmdletBinding()]
    param(
        [string] $ExplicitPath = '',

        [Parameter(Mandatory)]
        [string] $RepoRoot
    )

    if (-not [string]::IsNullOrWhiteSpace($ExplicitPath)) {
        return [System.IO.Path]::GetFullPath($ExplicitPath)
    }

    if (-not [string]::IsNullOrWhiteSpace($env:HKTAS_MODS_DIR)) {
        return [System.IO.Path]::GetFullPath($env:HKTAS_MODS_DIR)
    }

    $props = Get-LocalBuildProperties -RepoRoot $RepoRoot
    if (-not [string]::IsNullOrWhiteSpace($props.ModsDir)) {
        return [System.IO.Path]::GetFullPath($props.ModsDir)
    }

    if (-not [string]::IsNullOrWhiteSpace($props.ManagedDir)) {
        return [System.IO.Path]::GetFullPath((Join-Path $props.ManagedDir 'Mods'))
    }

    if (-not [string]::IsNullOrWhiteSpace($env:HKTAS_MANAGED_DIR)) {
        return [System.IO.Path]::GetFullPath((Join-Path $env:HKTAS_MANAGED_DIR 'Mods'))
    }

    throw "Hollow Knight Mods directory was not specified. Pass it explicitly, set HKTAS_MODS_DIR, or configure HKModsDir in LocalBuildProperties.props."
}

function Resolve-HKModInstallDir {
    [CmdletBinding()]
    param(
        [string] $ExplicitPath = '',

        [Parameter(Mandatory)]
        [string] $RepoRoot
    )

    if (-not [string]::IsNullOrWhiteSpace($ExplicitPath)) {
        return [System.IO.Path]::GetFullPath($ExplicitPath)
    }

    if (-not [string]::IsNullOrWhiteSpace($env:HKTAS_INSTALL_DIR)) {
        return [System.IO.Path]::GetFullPath($env:HKTAS_INSTALL_DIR)
    }

    $modsDir = Resolve-HKModsDir -RepoRoot $RepoRoot
    return [System.IO.Path]::GetFullPath((Join-Path $modsDir 'HollowKnightTAS'))
}

function Resolve-HKGameExecutable {
    [CmdletBinding()]
    param(
        [string] $ExplicitPath = '',

        [Parameter(Mandatory)]
        [string] $RepoRoot
    )

    if (-not [string]::IsNullOrWhiteSpace($ExplicitPath)) {
        return [System.IO.Path]::GetFullPath($ExplicitPath)
    }

    if (-not [string]::IsNullOrWhiteSpace($env:HKTAS_GAME_EXE)) {
        return [System.IO.Path]::GetFullPath($env:HKTAS_GAME_EXE)
    }

    $managedDir = ''
    if (-not [string]::IsNullOrWhiteSpace($env:HKTAS_MANAGED_DIR)) {
        $managedDir = [System.IO.Path]::GetFullPath($env:HKTAS_MANAGED_DIR)
    } else {
        $props = Get-LocalBuildProperties -RepoRoot $RepoRoot
        if (-not [string]::IsNullOrWhiteSpace($props.ManagedDir)) {
            $managedDir = [System.IO.Path]::GetFullPath($props.ManagedDir)
        }
    }

    if (-not [string]::IsNullOrWhiteSpace($managedDir)) {
        $dataDir = Split-Path -Parent $managedDir.TrimEnd('\', '/')
        if (-not [string]::IsNullOrWhiteSpace($dataDir)) {
            $gameDir = Split-Path -Parent $dataDir
            if (-not [string]::IsNullOrWhiteSpace($gameDir)) {
                return [System.IO.Path]::GetFullPath((Join-Path $gameDir 'hollow_knight.exe'))
            }
        }
    }

    throw "Hollow Knight executable (hollow_knight.exe) was not specified. Pass -GameExecutable, set HKTAS_GAME_EXE, or configure HKManagedDir in LocalBuildProperties.props."
}

function Resolve-GccExecutable {
    [CmdletBinding()]
    param(
        [string] $ExplicitPath = ''
    )

    if (-not [string]::IsNullOrWhiteSpace($ExplicitPath)) {
        return [System.IO.Path]::GetFullPath($ExplicitPath)
    }

    if (-not [string]::IsNullOrWhiteSpace($env:HKTAS_GCC_EXE)) {
        return [System.IO.Path]::GetFullPath($env:HKTAS_GCC_EXE)
    }

    $cmd = Get-Command gcc -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($null -ne $cmd -and -not [string]::IsNullOrWhiteSpace($cmd.Source)) {
        return [System.IO.Path]::GetFullPath($cmd.Source)
    }

    throw "x64 MinGW gcc.exe was not specified and was not found on PATH. Pass -GccExecutable, set HKTAS_GCC_EXE, or add MinGW bin directory to PATH."
}

function Resolve-PathWithEnvFallback {
    [CmdletBinding()]
    param(
        [string] $ExplicitPath = '',

        [Parameter(Mandatory)]
        [string] $EnvVarName,

        [Parameter(Mandatory)]
        [string] $DefaultPath
    )

    if (-not [string]::IsNullOrWhiteSpace($ExplicitPath)) {
        return [System.IO.Path]::GetFullPath($ExplicitPath)
    }

    $fromEnv = [Environment]::GetEnvironmentVariable($EnvVarName)
    if (-not [string]::IsNullOrWhiteSpace($fromEnv)) {
        return [System.IO.Path]::GetFullPath($fromEnv)
    }

    return [System.IO.Path]::GetFullPath($DefaultPath)
}
