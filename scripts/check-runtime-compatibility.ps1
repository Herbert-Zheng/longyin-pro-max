[CmdletBinding()]
param(
    [string]$RepoRoot = '',
    [string]$InteropAssembly,
    [string]$PluginRoot,
    [string[]]$PluginSource,
    [string]$RuntimeLog = '',
    [switch]$SkipRuntimeLog
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

. (Join-Path $PSScriptRoot 'plugin-source-set.ps1')

if ([string]::IsNullOrWhiteSpace($RepoRoot)) {
    $RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
}

if (-not $SkipRuntimeLog -and -not $RuntimeLog) {
    throw 'Specify -RuntimeLog <game>\BepInEx\LogOutput.log or use -SkipRuntimeLog for static checks.'
}
$bepInExRoot = if ($SkipRuntimeLog) {
    Join-Path $RepoRoot 'dist\BepInEx'
} else {
    Split-Path -Parent ([System.IO.Path]::GetFullPath($RuntimeLog))
}
if (-not $InteropAssembly) {
    $InteropAssembly = Join-Path $bepInExRoot 'interop\Assembly-CSharp.dll'
}
if (-not $PluginRoot) {
    $PluginRoot = Join-Path $bepInExRoot 'plugins'
}

if (-not $PluginSource) {
    $PluginSource = @(
        (Join-Path $RepoRoot 'mod-src\LongYinProMax\LongYinProMax.cs'),
        (Join-Path $RepoRoot 'mod-src\LongYinBattleTurbo\LongYinBattleTurbo.cs'),
        (Join-Path $RepoRoot 'mod-src\LongYinHorseStaminaMultiplier\LongYinHorseStaminaMultiplier.cs'),
        (Join-Path $RepoRoot 'mod-src\LongYinSkipIntro\LongYinSkipIntro.cs')
    )
}

$failures = [System.Collections.Generic.List[string]]::new()

foreach ($requiredPath in @($InteropAssembly) + @($PluginSource)) {
    if (-not (Test-Path -LiteralPath $requiredPath -PathType Leaf)) {
        throw "Required compatibility input is missing: $requiredPath"
    }
}

$proMaxSource = $PluginSource | Where-Object { [System.IO.Path]::GetFileName($_) -eq 'LongYinProMax.cs' } | Select-Object -First 1
if (-not $proMaxSource) {
    throw 'LongYinProMax.cs is required for the static compatibility check.'
}
$sourceText = Get-PluginSourceText -SourcePath $proMaxSource
$sourceHasStaticHeroTagReference =
    $sourceText -match '(?m)(?:\.|\?\.)heroTagDataBase\b'
$sourceUsesPrivateIdentifyAnswer =
    $sourceText -match '(?m)(?:\.|\?\.)correctTreasure\b|Safe(?:Property|Field)\([^\r\n]*["'']correctTreasure["'']'
$sourceRegistersManagedUnityClickListener =
    $sourceText -match '(?m)\.onClick\.AddListener\s*\('

if ($sourceHasStaticHeroTagReference) {
    $failures.Add(
        'The plugin still contains a static GameDataController.heroTagDataBase reference; this optional native accessor has already failed with MissingMethodException and must be capability-detected dynamically.'
    )
}

if ($sourceUsesPrivateIdentifyAnswer) {
    $failures.Add(
        'The treasure-identify assist still reads IdentifyMatchController.correctTreasure. The current implementation must select by the player-visible ItemData.GetTreasureValue(true) appraisal instead of the private answer list.'
    )
}

if ($sourceRegistersManagedUnityClickListener) {
    $failures.Add(
        'The plugin registers a managed Unity onClick listener. This game build crashes in DelegateSupport.ConvertDelegate; route custom button clicks through the patched Button.OnPointerClick method instead.'
    )
}

$requiredInteropMembers = [ordered]@{
    PlotController = @(
        'ShowGovernStorage',
        'ShowAuctionItem',
        'HidePlotItem',
        'ClearPlotItem',
        'FreshAuctionItem',
        'GenerateAuctionItem',
        'FinishRecruitHero',
        'ExternalStorageInteract',
        'ShowExternalStorage',
        'ChooseItemIntoExternalStorage',
        'ItemIntoExternalStorageSure',
        'ChooseDeleteItemExternalStorage',
        'DeleteItemExternalStorageSure',
        'Update',
        'plotPanel',
        'plotItemGrid',
        'tempPlotShop',
        'nowEvent'
    )
    GameController = @('RefreshGovernStorage', 'CheckGameResultTrigger', 'worldData')
    GameDataController = @('GetExternalStorageMaxValue', 'ExternalStorage', 'ChangeAchStats', 'CheckAch', 'playerPrefData')
    WorldData = @('governStorage', 'RemoveTempHero', 'monthFreshBountyTime', 'HaveGameResultTriggered')
    RecruitUIController = @('ShowRecruitUI', 'HideRecruitUI', 'recruitUIPanel', 'sureButton', 'cancelButton')
    RecruitUIType = @('Normal', 'Hire')
    HeroIconController = @('heroData')
    HeroData = @('isTempHero')
    BountyUIController = @('Instance', 'FreshBountyButtonClicked', 'FreshBounty', 'bountyUIPanel', 'targetBuildingData')
    BountyType = @('ForceBounty', 'CommonBounty', 'GovernBounty', 'NpcBounty')
    AreaBuildingData = @('Clone', 'buildingID', 'missionDatas', 'missionNumCount')
    MissionData = @('missionBountyType')
    WorldEventController = @('GetWorldEventRandomDifficulty')
    WorldEventDataBase = @('name', 'eventData')
    EventData = @('eventName', 'eventItemList', 'difficulty', 'randomSeed')
    IdentifyMatchController = @(
        'ShowIdentifyMatchUI',
        'HideIdentifyMatchUI',
        'SetNowChooseTreasure',
        'identifyMatchUIPanel',
        'sureButton'
    )
    TradeUIController = @('rightList', 'tradeUI', 'tradeUIType', 'leftResourceLabel', 'HideTradeUI', 'TradeIconClicked', 'FreshResourceLabel')
    TradeUIType = @('GovernStorage', 'Shop')
    ItemListData = @('Clone', 'allItem')
    ItemListController = @('itemGrid')
    ItemIconController = @('itemData')
    ItemData = @('GetTreasureValue', 'type', 'rareLv', 'itemLv')
    HeroSpeAddData = @('GetDescribe')
    ItemType = @('Material')
}

# Read metadata only. Use the repository's Cecil, never load code from the game.
Add-Type -Path (Join-Path $RepoRoot 'dist\BepInEx\core\Mono.Cecil.dll')
$interop = [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Resolve-Path -LiteralPath $InteropAssembly).Path)
try {
    $interopHasHeroTagDatabase = $false
    foreach ($typeName in $requiredInteropMembers.Keys) {
        $type = $interop.MainModule.GetType($typeName)
        if (!$type) {
            $failures.Add("Required interop type is missing: $typeName")
            continue
        }
        $names = @($type.Fields) + @($type.Properties) + @($type.Methods) | ForEach-Object Name
        if ($typeName -eq 'GameDataController') {
            $interopHasHeroTagDatabase = $names -ccontains 'heroTagDataBase'
        }
        foreach ($memberName in $requiredInteropMembers[$typeName]) {
            if ($names -cnotcontains $memberName) {
                $failures.Add("Required interop capability is missing: $typeName.$memberName")
            }
        }
    }

    # Optional parameters still change the compiled call signature. Check every
    # shipped plugin, including the two binary-only plugins.
    $pluginNames = @($PluginSource | ForEach-Object { [IO.Path]::ChangeExtension([IO.Path]::GetFileName($_), '.dll') })
    $pluginNames += 'LongYinQuestSnapshot.dll', 'LongYinSkillTalentGrant.dll'
    foreach ($name in $pluginNames) {
        $path = Join-Path $PluginRoot $name
        $plugin = [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Resolve-Path -LiteralPath $path).Path)
        try {
            $count = 0
            foreach ($ref in $plugin.MainModule.GetMemberReferences()) {
                if ($ref.DeclaringType.Scope.Name -cne 'Assembly-CSharp') { continue }
                $count++
                if ($ref.DeclaringType.FullName -ceq 'ForceData' -and $ref.Name -ceq 'GetForceName') {
                    $failures.Add("$name statically binds ForceData.GetForceName. The old and new games require different signatures.")
                }
                $type = $interop.MainModule.GetType($ref.DeclaringType.FullName)
                $found = $false
                if ($type) {
                    if ($ref -is [Mono.Cecil.MethodReference]) {
                        foreach ($method in $type.Methods) {
                            if ($method.Name -ceq $ref.Name -and $method.HasThis -eq $ref.HasThis -and
                                $method.FullName -ceq $ref.FullName) {
                                $found = $true
                                break
                            }
                        }
                    } else {
                        $found = @($type.Fields | ForEach-Object FullName) -ccontains $ref.FullName
                    }
                }
                if (!$found) { $failures.Add("$name requires missing signature: $($ref.FullName)") }
            }
            Write-Host "$name checked $count Assembly-CSharp references"
        }
        finally {
            $plugin.Dispose()
        }
    }
}
finally {
    $interop.Dispose()
}

if (-not $SkipRuntimeLog) {
    if (-not (Test-Path -LiteralPath $RuntimeLog -PathType Leaf)) {
        $failures.Add("Runtime log is missing: $RuntimeLog")
    }
    else {
        $logText = Get-Content -LiteralPath $RuntimeLog -Raw
        $runtimePatterns = @(
            'MissingMethodException',
            'MissingFieldException',
            'TypeLoadException',
            'HarmonyException',
            '\[SkillDisplay\] Skill book ownership lookup failed',
            'Could not patch',
            'Unhandled exception'
        )

        foreach ($pattern in $runtimePatterns) {
            if ($logText -match $pattern) {
                $failures.Add("Runtime compatibility failure matched: $pattern")
            }
        }

        $degradedLines = @($logText -split "`r?`n" | Where-Object {
            $_ -match '\[Compatibility\].*(?::\s*|;\s*| is )(?:SKIPPED|PARTIAL|DEGRADED)\b'
        })
        foreach ($line in $degradedLines) {
            $failures.Add("Unexpected compatibility degradation: $($line.Trim())")
        }

        $requiredMarkers = @(
            'LongYin Pro Max loaded',
            'LongYin Battle Turbo 1.1.2 loaded',
            'LongYin Horse Stamina Multiplier 1.0.1 loaded',
            'LongYin Skip Intro 1.0.1 loaded',
            '[Compatibility] Summary:',
            '[Compatibility] Auction preview refresh: ENABLED',
            '[Compatibility] Government storage refresh: ENABLED',
            '[Compatibility] Treasure pavilion capacity multiplier: ENABLED',
            '[Compatibility] Yellow Crane Tower candidate refresh: ENABLED',
            '[Compatibility] Commission refresh: ENABLED',
            '[Compatibility] Treasure identify assist: ENABLED',
            '[Compatibility] Hero tag database: ENABLED'
        )
        foreach ($marker in $requiredMarkers) {
            if (-not $logText.Contains($marker)) {
                $failures.Add("Runtime compatibility marker is missing: $marker")
            }
        }

        $logItem = Get-Item -LiteralPath $RuntimeLog
        $gameRoot = Split-Path -Parent $bepInExRoot
        $runtimeInputs = @(
            (Join-Path $gameRoot 'GameAssembly.dll'),
            (Join-Path $gameRoot 'LongYinLiZhiZhuan_Data\il2cpp_data\Metadata\global-metadata.dat'),
            $InteropAssembly
        )
        foreach ($name in $pluginNames) {
            $runtimeInputs += Join-Path $PluginRoot $name
        }
        foreach ($inputPath in $runtimeInputs) {
            if ((Test-Path -LiteralPath $inputPath) -and
                $logItem.LastWriteTimeUtc -lt (Get-Item -LiteralPath $inputPath).LastWriteTimeUtc) {
                $failures.Add("Runtime log predates $inputPath. Restart the updated game before checking compatibility.")
            }
        }
    }
}

Write-Host "Interop: $InteropAssembly"
Write-Host "Plugin sources: $($PluginSource -join ', ')"
Write-Host "Interop exposes heroTagDataBase: $interopHasHeroTagDatabase"
Write-Host "Plugin has static heroTagDataBase reference: $sourceHasStaticHeroTagReference"
Write-Host "Plugin reads private identify answer list: $sourceUsesPrivateIdentifyAnswer"
Write-Host "Plugin registers managed Unity onClick listeners: $sourceRegistersManagedUnityClickListener"

if ($failures.Count -gt 0) {
    foreach ($failure in $failures) {
        Write-Host "ERROR: $failure" -ForegroundColor Red
    }

    exit 1
}

Write-Host 'Runtime compatibility check passed.' -ForegroundColor Green
