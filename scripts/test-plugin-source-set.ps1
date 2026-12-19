[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

. (Join-Path $PSScriptRoot 'plugin-source-set.ps1')

function Assert-Equal($Expected, $Actual, [string]$Label) {
    if ($Expected -ne $Actual) {
        throw "$Label 断言失败：expected=$Expected, actual=$Actual"
    }
}

$fixtureRoot = Join-Path ([System.IO.Path]::GetTempPath()) ("longyin-plugin-source-set-{0}" -f [guid]::NewGuid().ToString('N'))
try {
    New-Item -ItemType Directory -Path $fixtureRoot | Out-Null
    $entryPath = Join-Path $fixtureRoot 'Example.cs'
    $alphaPath = Join-Path $fixtureRoot 'Example.Alpha.cs'
    $zetaPath = Join-Path $fixtureRoot 'Example.Zeta.cs'
    [System.IO.File]::WriteAllText($entryPath, 'entry', [System.Text.UTF8Encoding]::new($false))
    [System.IO.File]::WriteAllText($zetaPath, 'zeta', [System.Text.UTF8Encoding]::new($false))
    [System.IO.File]::WriteAllText($alphaPath, 'alpha', [System.Text.UTF8Encoding]::new($false))

    $sourceSet = Get-PluginSourceSet -SourcePath $entryPath
    Assert-Equal 3 $sourceSet.Files.Count '拆分源码数量'
    Assert-Equal 'Example.cs' ([System.IO.Path]::GetFileName($sourceSet.Files[0])) '入口源码优先'
    Assert-Equal 'Example.Alpha.cs' ([System.IO.Path]::GetFileName($sourceSet.Files[1])) '拆分源码按名称排序'
    Assert-Equal 'Example.Zeta.cs' ([System.IO.Path]::GetFileName($sourceSet.Files[2])) '拆分源码按名称排序末项'
    Assert-Equal "entry`nalpha`nzeta" (Get-PluginSourceText -SourcePath $entryPath) '合并检查文本'

    $firstHash = $sourceSet.Sha256
    [System.IO.File]::WriteAllText($zetaPath, 'changed', [System.Text.UTF8Encoding]::new($false))
    $secondHash = (Get-PluginSourceSet -SourcePath $entryPath).Sha256
    if ($firstHash -eq $secondHash) {
        throw '任一拆分源码变化都必须改变源码指纹。'
    }

    $singlePath = Join-Path $fixtureRoot 'Standalone.cs'
    [System.IO.File]::WriteAllText($singlePath, 'standalone', [System.Text.UTF8Encoding]::new($false))
    $singleSourceSet = Get-PluginSourceSet -SourcePath $singlePath
    Assert-Equal 1 $singleSourceSet.Files.Count '单文件兼容数量'
    Assert-Equal ((Get-FileHash -LiteralPath $singlePath -Algorithm SHA256).Hash.ToLowerInvariant()) $singleSourceSet.Sha256 '单文件哈希兼容'

    Write-Host 'Plugin source set tests passed.' -ForegroundColor Green
}
finally {
    if (Test-Path -LiteralPath $fixtureRoot) {
        Remove-Item -LiteralPath $fixtureRoot -Recurse -Force
    }
}
