#Requires -Version 7
<#
.SYNOPSIS
  インストール → 起動 → 上書きインストール → アンインストールを試す。
  この PC の GameCont を実際に入れ替えるので、CI 専用。
#>
param([Parameter(Mandatory)][string]$Installer)

$ErrorActionPreference = 'Stop'
if (-not $env:CI) { throw 'CI でだけ実行できます（インストール済みの GameCont を消してしまうため）' }

$app = "$env:LOCALAPPDATA\Programs\GameCont"
$exe = "$app\GameCont.exe"
$data = "$env:APPDATA\GameCont\library.json"

function Invoke-Setup([string]$Path) {
    $process = Start-Process $Path '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART' -PassThru
    if (-not $process.WaitForExit(120000)) { $process.Kill($true); throw "$Path が終わりません" }
    if ($process.ExitCode -ne 0) { throw "$Path が終了コード $($process.ExitCode) で失敗しました" }
}

$setup = (Resolve-Path $Installer).Path
Invoke-Setup $setup
if (-not (Test-Path $exe)) { throw "$exe がありません" }
$expected = 'README', 'GameCont-LICENSE', 'dotnet-LICENSE', 'dotnet-library-license', 'dotnet-third-party-notices', 'wpf-third-party-notices'
foreach ($name in $expected) {
    if (-not (Get-Item "$app\licenses\$name.txt" -ErrorAction Ignore).Length) { throw "ライセンスの $name.txt がありません" }
}

$process = Start-Process $exe -PassThru
Start-Sleep 5
if ($process.HasExited) { throw "起動してすぐに終了しました（終了コード $($process.ExitCode)）" }
$process.Refresh()
if ($process.MainWindowTitle -ne 'GameCont') { throw "メイン画面が出ていません: '$($process.MainWindowTitle)'" }
$process.Kill()
$process.WaitForExit()

New-Item (Split-Path $data) -ItemType Directory -Force | Out-Null
'[]' | Set-Content $data
Invoke-Setup $setup
Invoke-Setup "$app\unins000.exe"

# アンインストーラーは自分の写しに処理を任せて先に終わるので、消えるまで待つ
for ($i = 0; $i -lt 30 -and (Test-Path $exe); $i++) { Start-Sleep 1 }
if (Test-Path $exe) { throw 'アンインストールしても実行ファイルが残っています' }
if (-not (Test-Path $data)) { throw 'アンインストールでライブラリのデータが消えました' }
'OK'
