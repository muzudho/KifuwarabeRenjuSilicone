# KifuwarabeRenjuSilicone

きふわらべ Silicone は、ローカル PC で動かす連珠の思考エンジンです。Silicone はきふわらべの型番で、玩具の素材にちなんでいます。

## 開発版 0.2.0：機能オプション

エンジンの本体・プロジェクトはひとつです。ゲームオアシスのエントリーごとに `ImmediateWin`（即勝ち）、`ImmediateDefense`（即負け防御）、`DoubleThreat`（両狙い）、`PreemptiveDefense`（先回り防御）を `true` / `false`（または `1` / `0`）で指定できます。省略時はすべて有効です。機能の一部を無効にして比較できます。未知のオプションや不正値はエラーとして返し、部分適用しません。

```json
{"type":"hello","protocol":"renju-json-v1","options":{"ImmediateWin":"true","ImmediateDefense":"false","DoubleThreat":"false","PreemptiveDefense":"false"}}
```

ready 応答に `acceptedOptions` として実効設定を返します。対局側は適用確認後に開始し、棋譜に設定を保存します。従来の options を省略するクライアントでも動作します。各対局の黒白は別プロセスなので、設定を共有しません。

OasisRenju のリーグは1本体を9つの設定で比較し、ソース更新は固定したコピーからビルド・検証して、休止中に候補を取り込みます。作業中ソースの固定には明示指定が必要で、自動監視はクリーンなコミットだけを対象にします。今後機能を追加する場合は、比較用の既存設定の意味を変えず、対応するオプションと適用確認を追加してください。

## 開発方針

- C# で実装し、まず合法手の選択から始め、CPU で動く探索と局面評価を今後追加します。
- 局面を受け取って候補手を調べ、選んだ一手を対局側へ返します。初版の通信仕様は `renju-json-v1` です。
- [OasisRenju](https://github.com/muzudho/OasisRenju) が対局進行と公式ルールに基づく勝敗・禁手の最終判定を担当します。

開発中のソースでは、合法な即勝ちを盤全体から探して優先します。自分の即勝ちがなく、相手の勝ち点が一つなら、そこへの着手が合法なときにふさぎます。相手に即勝ちがなく、自分の勝ち点を同時に二つ作れる合法手があれば、次にその手を選びます。いずれにも該当しない局面では、近い空点から合法手を選びます。

## 初版 0.1.0 の起動・登録

[GitHub Releases](https://github.com/muzudho/KifuwarabeRenjuSilicone/releases) の `KifuwarabeRenjuSilicone-v0.1.0-win-x64.zip` をすべて展開し、ゲームオアシスの［エンジン登録］で `KifuwarabeRenjuSilicone.exe` を選びます。Windows x64・.NET ランタイム同梱で、引数は空、作業フォルダーは exe のフォルダーです。詳しくは同梱の `START-HERE.txt` を参照してください。

.NET 8 SDK 以降でビルドします。隣に OasisRenju のチェックアウトが必要です。GUI が所有する `OasisRenju.Rules` を参照し、黒の禁手を避ける同じ判定を使います。実行時は独立したプロセスで、GUI の実行は不要です。

```powershell
./scripts/Publish-Engine.ps1
./artifacts/engine/KifuwarabeRenjuSilicone.exe
# ランタイム同梱 ZIP と SHA-256 の作成（出力先は未使用のフォルダー）
./scripts/Publish-Engine.ps1 -Destination artifacts/releases/KifuwarabeRenjuSilicone-v0.1.0-win-x64 -SelfContained -Package
```

初版は中央開始・色固定の簡易開始方式で合法手を返します。近くの空点をランダム順に調べ、合法な一手を選びます。強さを狙う探索・局面評価・タラグチ10は未実装です。

ゲームオアシスの［エンジン登録］でこの exe を指定できます。引数は空、作業フォルダーは exe のフォルダーです。GTP や USI ではなく下記の連珠専用通信で動きます。対局するには OasisRenju の［連珠ローカルマッチ］を使います。
両方を配置・自動登録する場合は **OasisRenju 側** で `./scripts/Publish-LocalMatch.ps1 -Register` を実行します。

## 通信 renju-json-v1

標準入力・標準出力の1行1 JSON、UTF-8です。標準出力は応答専用。起動後に以下を送ります。

```json
{"type":"hello","protocol":"renju-json-v1"}
```

```json
{"type":"ready","protocol":"renju-json-v1","name":"Kifuwarabe Silicone","version":"0.1.0"}
```

各着手で初手からの全着手列を渡します。座標は左上が `(0,0)`、右下が `(14,14)`、中央は `(7,7)`。黒白交互で、パスは `(-1,-1)` です。

```json
{"type":"go","moves":[{"x":7,"y":7}]}
```

応答例（座標はランダムに変わります）：

```json
{"type":"bestmove","move":{"x":8,"y":7}}
```

不正な着手列・終局後の要求・不明なコマンドには `{"type":"error","message":"..."}` を返します。終了は `{"type":"quit"}` または EOF。GUI は応答した手を独立して再検証します。

検証は OasisRenju 側の `dotnet run --project tests/OasisRenju.Checks.csproj -c Release` で、実エンジンを子プロセスとして起動して行います。
