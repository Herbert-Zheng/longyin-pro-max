Set-StrictMode -Version Latest

function Get-PluginSourceSet {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory = $true)]
        [string]$SourcePath
    )

    $entryPath = (Resolve-Path -LiteralPath $SourcePath).Path
    if ([System.IO.Path]::GetExtension($entryPath) -ne '.cs') {
        throw "插件入口源码必须是 C# 文件：$entryPath"
    }

    $sourceDirectory = Split-Path -Parent $entryPath
    $sourceName = [System.IO.Path]::GetFileNameWithoutExtension($entryPath)
    $splitFiles = @(
        Get-ChildItem -LiteralPath $sourceDirectory -File -Filter "$sourceName.*.cs" |
            ForEach-Object { $_.FullName }
    )
    [Array]::Sort($splitFiles, [System.StringComparer]::Ordinal)
    $files = @($entryPath) + $splitFiles

    $entries = @(
        foreach ($file in $files) {
            [pscustomobject]@{
                Path         = $file
                RelativePath = [System.IO.Path]::GetFileName($file)
                Sha256       = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant()
            }
        }
    )

    if ($entries.Count -eq 1) {
        $sourceHash = $entries[0].Sha256
    }
    else {
        $fingerprint = $entries |
            ForEach-Object { "$($_.RelativePath)`t$($_.Sha256)" } |
            Join-String -Separator "`n"
        $bytes = [System.Text.Encoding]::UTF8.GetBytes($fingerprint)
        $sourceHash = [Convert]::ToHexString([System.Security.Cryptography.SHA256]::HashData($bytes)).ToLowerInvariant()
    }

    [pscustomobject]@{
        EntryPath = $entryPath
        Files     = @($files)
        Entries   = @($entries)
        Sha256    = $sourceHash
    }
}

function Get-PluginSourceText {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory = $true)]
        [string]$SourcePath
    )

    $sourceSet = Get-PluginSourceSet -SourcePath $SourcePath
    return (($sourceSet.Files | ForEach-Object {
        (Get-Content -Raw -LiteralPath $_ -Encoding UTF8).TrimEnd("`r", "`n")
    }) -join "`n")
}
