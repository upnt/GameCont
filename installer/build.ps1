#Requires -Version 7
<#
.SYNOPSIS
  .NET 同梱でアプリを publish し、プラグインと一緒に Inno Setup 6 でインストーラーにする。
  結果は artifacts/ に GameCont-<Version>-setup.exe と SHA256SUMS.txt として出る。
.PARAMETER PluginCatalog
  プラグインの一覧の場所。手元の plugins.json も指定できる
#>
param([Parameter(Mandatory)][string]$Version, [string]$PluginCatalog = 'https://upnt.github.io/GameCont-plugins/plugins.json')

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$root = Split-Path $PSScriptRoot
$artifacts = Join-Path $root 'artifacts'
$publish = Join-Path $artifacts 'publish'
$name = "GameCont-$Version-setup"

$iscc = @(
    (Get-Command iscc -ErrorAction Ignore)?.Source
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
) | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
if (-not $iscc) { throw 'Inno Setup 6 が見つかりません（winget install JRSoftware.InnoSetup で入ります）' }

# 前回の publish に残った古いファイルを混ぜない
if (Test-Path $publish) { Remove-Item $publish -Recurse -Force }

dotnet publish (Join-Path $root 'GameCont.csproj') -c Release -r win-x64 --self-contained true `
    -p:Version=$Version -p:DebugType=none -o $publish

# 最初に選べるプラグインを、アプリと同じ配布元の一覧から取って入れる
$bundled = Join-Path $artifacts 'bundled-plugins'
if (Test-Path $bundled) { Remove-Item $bundled -Recurse -Force }
$download = New-Item (Join-Path $bundled 'zip') -ItemType Directory
$isLocal = Test-Path $PluginCatalog
$catalog = $isLocal ? (Get-Content $PluginCatalog -Raw | ConvertFrom-Json) : (Invoke-RestMethod $PluginCatalog)
$script = Get-Content (Join-Path $PSScriptRoot 'GameCont.iss') -Raw
foreach ($id in [regex]::Matches($script, '\{#PluginsDir\}\\([a-z0-9-]+)\\').ForEach({ $_.Groups[1].Value })) {
    $plugin = $catalog.plugins | Where-Object id -CEQ $id
    if (-not $plugin) { throw "配布元の一覧に $id がありません: $PluginCatalog" }
    $zip = Join-Path $download "$id.zip"
    if ($isLocal) { Copy-Item (Join-Path (Split-Path $PluginCatalog) $plugin.url) $zip } else { Invoke-WebRequest $plugin.url -OutFile $zip }
    if ((Get-FileHash $zip -Algorithm SHA256).Hash -ne $plugin.sha256) { throw "$id の SHA-256 が一覧と違います" }
    Expand-Archive $zip (Join-Path $bundled $id)
    "$id $($plugin.version)"
}
# ライセンスをアプリと一緒に入れる。.NET の表示は、同梱した版のパッケージから取る
$licenses = New-Item (Join-Path $publish 'licenses') -ItemType Directory
$sources = Join-Path $PSScriptRoot 'licenses'
$runtime = (Get-Content (Join-Path $publish 'GameCont.runtimeconfig.json') | ConvertFrom-Json).runtimeOptions.includedFrameworks |
    Where-Object name -EQ 'Microsoft.NETCore.App'
$packages = (dotnet nuget locals global-packages --list) -replace '^global-packages:\s*', ''
$pack = Join-Path $packages "microsoft.netcore.app.runtime.win-x64/$($runtime.version)"
Copy-Item (Join-Path $root 'LICENSE') (Join-Path $licenses 'GameCont-LICENSE.txt')
Copy-Item (Join-Path $pack 'LICENSE.TXT') (Join-Path $licenses 'dotnet-LICENSE.txt')
Copy-Item (Join-Path $pack 'THIRD-PARTY-NOTICES.TXT') (Join-Path $licenses 'dotnet-third-party-notices.txt')
Copy-Item (Join-Path $sources 'README.txt'), (Join-Path $sources 'dotnet-library-license.txt'),
    (Join-Path $sources 'wpf-third-party-notices.txt') $licenses

# インストール時の同意画面に出す文章（Microsoft の条件で、利用者の同意が必要）
$rule = "`n" + '=' * 60 + "`n`n"
$agreement = Join-Path $artifacts 'agreement.txt'
@((Join-Path $sources 'agreement-intro.txt'), (Join-Path $root 'LICENSE'), (Join-Path $sources 'dotnet-library-license.txt')) |
    ForEach-Object { (Get-Content $_ -Raw).Trim() } | Join-String -Separator $rule | Set-Content $agreement -Encoding utf8BOM

& $iscc /Qp "/DAppVersion=$Version" "/DNumericVersion=$($Version.Split('-')[0])" `
    "/DSourceDir=$publish" "/DPluginsDir=$bundled" "/DAgreement=$agreement" "/O$artifacts" "/F$name" (Join-Path $PSScriptRoot 'GameCont.iss')

$hash = (Get-FileHash (Join-Path $artifacts "$name.exe") -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  $name.exe" | Set-Content (Join-Path $artifacts 'SHA256SUMS.txt')
Get-Item (Join-Path $artifacts "$name.exe") | Select-Object Name, Length
