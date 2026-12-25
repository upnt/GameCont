#Requires -Version 7
<#
.SYNOPSIS
  .NET 同梱でアプリを publish し、Inno Setup 6 でインストーラーを作る。
  結果は artifacts/ に GameCont-<Version>-setup.exe と SHA256SUMS.txt として出る。
#>
param([Parameter(Mandatory)][string]$Version)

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
    "/DSourceDir=$publish" "/DAgreement=$agreement" "/O$artifacts" "/F$name" (Join-Path $PSScriptRoot 'GameCont.iss')

$hash = (Get-FileHash (Join-Path $artifacts "$name.exe") -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  $name.exe" | Set-Content (Join-Path $artifacts 'SHA256SUMS.txt')
Get-Item (Join-Path $artifacts "$name.exe") | Select-Object Name, Length
