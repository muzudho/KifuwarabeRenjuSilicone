param([string]$Destination = 'artifacts/engine', [switch]$SelfContained, [switch]$Package)
$ErrorActionPreference = 'Stop'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$repo = Split-Path $PSScriptRoot -Parent
$version=[string]([xml](Get-Content -Raw -LiteralPath (Join-Path $repo 'KifuwarabeRenjuSilicone.csproj'))).Project.PropertyGroup.Version
$output = [IO.Path]::GetFullPath((Join-Path $repo $Destination))
if (-not $output.StartsWith($repo + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) { throw 'Output must stay inside KifuwarabeRenjuSilicone' }
if ($Package -and ((Test-Path -LiteralPath $output) -or (Test-Path -LiteralPath ($output + '.zip')))) { throw 'Package output already exists; choose a fresh directory' }
dotnet publish (Join-Path $repo 'KifuwarabeRenjuSilicone.csproj') -c Release -r win-x64 --self-contained $SelfContained.IsPresent.ToString().ToLowerInvariant() -p:NuGetAudit=false --ignore-failed-sources -o $output
if ($LASTEXITCODE -ne 0) { throw 'Engine publish failed' }
if ($Package) {
    $readme = @'
Kifuwarabe Renju Silicone v__VERSION__ / Windows x64

1. ZIP 内のすべてのファイルを、固定のフォルダーへ展開します。
2. ゲームオアシスの［エンジン登録］で KifuwarabeRenjuSilicone.exe を選びます。
3. 引数は空、作業フォルダーは exe のフォルダーです。
4. OasisRenju の［連珠ローカルマッチ］でこのエンジンを選びます。

通信仕様は renju-json-v1 です。GTP / USI の対局には使えません。
コンソールを直接開くと入力待ちになります。通常はプレイルームから起動します。
即勝ち・即負け防御・両狙い・先回り防御を備えた単一エンジンです。
エントリーのオプションで ImmediateWin / ImmediateDefense / DoubleThreat /
PreemptiveDefense を true / false にできます。省略時はすべて有効です。
hello の options で設定し、ready の acceptedOptions で適用結果を確認できます。
機能が該当しない局面では近くの合法手を選びます。タラグチ10は未対応です。
複数設定のリーグは連珠ローカル対局コネクター v0.2.0 以降で利用できます。
SelfContained で作成した配布版は .NET ランタイムを同梱します。
OasisRenju の配布 ZIP にも同じエンジンが含まれます。
'@
    [IO.File]::WriteAllText((Join-Path $output 'START-HERE.txt'), $readme.Replace('__VERSION__',$version))
    if (Get-ChildItem -LiteralPath $output -Recurse -File | Where-Object { $_.Name -like '*.local.json' -or $_.Extension -in @('.log','.bak') }) { throw 'Private files must not be packaged' }
    Compress-Archive -Path (Join-Path $output '*') -DestinationPath ($output + '.zip') -CompressionLevel Optimal
    $hash = (Get-FileHash -LiteralPath ($output + '.zip') -Algorithm SHA256).Hash.ToLowerInvariant()
    [IO.File]::WriteAllText($output + '.zip.sha256', "$hash  $([IO.Path]::GetFileName($output)).zip`n")
}
Write-Output "ENGINE_OUTPUT=$output"
