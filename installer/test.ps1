#Requires -Version 7
<#
.SYNOPSIS
  インストール → 起動 → 上書きインストール → アンインストールと、プラグインの選択を試す。
  この PC の GameCont を実際に入れ替えるので、CI 専用。
#>
param([Parameter(Mandatory)][string]$Installer)

$ErrorActionPreference = 'Stop'
if (-not $env:CI) { throw 'CI でだけ実行できます（インストール済みの GameCont を消してしまうため）' }

$app = "$env:LOCALAPPDATA\Programs\GameCont"
$exe = "$app\GameCont.exe"
$data = "$env:APPDATA\GameCont\library.json"
$plugins = "$env:APPDATA\GameCont\plugins"

function Invoke-Setup([string]$Path, [string]$Options = '') {
    $process = Start-Process $Path "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART $Options" -PassThru
    if (-not $process.WaitForExit(120000)) { $process.Kill($true); throw "$Path が終わりません" }
    if ($process.ExitCode -ne 0) { throw "$Path が終了コード $($process.ExitCode) で失敗しました" }
}

function Assert-Plugins([string]$Expected, [string]$When) {
    $actual = (Get-ChildItem $plugins -Name -ErrorAction Ignore | Sort-Object) -join ' '
    if ($actual -ne $Expected) { throw "${When}: プラグインが違います: '$actual'（正しくは '$Expected'）" }
}

# アンインストーラーは自分の写しに処理を任せて先に終わるので、消えるまで待つ
function Invoke-Uninstall {
    Invoke-Setup "$app\unins000.exe"
    for ($i = 0; $i -lt 30 -and ((Test-Path $exe) -or (Test-Path "$app\unins000.exe")); $i++) { Start-Sleep 1 }
    if (Test-Path $exe) { throw 'アンインストールしても実行ファイルが残っています' }
}

$setup = (Resolve-Path $Installer).Path

# プラグインなし。そのまま上書きしても、増えない
Invoke-Setup $setup '/TYPE=none'
Assert-Plugins '' 'プラグインなし'
Invoke-Setup $setup
Assert-Plugins '' 'プラグインなしの上書き'
Invoke-Uninstall

# 選んで入れる
Invoke-Setup $setup '/COMPONENTS=steam,tiles'
Assert-Plugins 'steam view-tiles' '選んで入れる'
Invoke-Uninstall
Remove-Item $plugins -Recurse

# 何も選ばなければ標準
Invoke-Setup $setup
if (-not (Test-Path $exe)) { throw "$exe がありません" }
$expected = 'README', 'GameCont-LICENSE', 'dotnet-LICENSE', 'dotnet-library-license', 'dotnet-third-party-notices', 'wpf-third-party-notices'
foreach ($name in $expected) {
    if (-not (Get-Item "$app\licenses\$name.txt" -ErrorAction Ignore).Length) { throw "ライセンスの $name.txt がありません" }
}

Assert-Plugins 'battlenet epic gog igdb steam ubisoft' '標準'

$process = Start-Process $exe -PassThru
Start-Sleep 5
if ($process.HasExited) { throw "起動してすぐに終了しました（終了コード $($process.ExitCode)）" }
$process.Refresh()
if ($process.MainWindowTitle -ne 'GameCont') { throw "メイン画面が出ていません: '$($process.MainWindowTitle)'" }
$process.Kill()
$process.WaitForExit()

New-Item (Split-Path $data) -ItemType Directory -Force | Out-Null
'[]' | Set-Content $data
# アプリで削除したプラグインは、上書きインストールで戻らない。残りはアンインストールしても残る
Remove-Item "$plugins\gog" -Recurse
Invoke-Setup $setup
Assert-Plugins 'battlenet epic igdb steam ubisoft' '標準の上書き'
Invoke-Uninstall
Assert-Plugins 'battlenet epic igdb steam ubisoft' 'アンインストール'
if (-not (Test-Path $data)) { throw 'アンインストールでライブラリのデータが消えました' }
'OK'
