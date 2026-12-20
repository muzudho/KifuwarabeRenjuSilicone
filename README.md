# KifuwarabeRenjuSilicone

きふわらべ Silicone は、ローカル PC で動かす連珠の思考エンジンです。Silicone はきふわらべの型番で、玩具の素材にちなんでいます。

## 開発版 0.2.0：機能オプション

エンジンの本体・プロジェクトはひとつです。ゲームオアシスのエントリーごとに `ImmediateWin`（即勝ち）、`ImmediateDefense`（即負け防御）、`DoubleThreat`（両狙い）、`PreemptiveDefense`（先回り防御）を `true` / `false`（または `1` / `0`）で指定できます。省略時はすべて有効です。機能の一部を無効にして比較できます。未知のオプションや不正値はエラーとして返し、部分適用しません。

```json
{"type":"hello","protocol":"renju-json-v1","options":{"ImmediateWin":"true","ImmediateDefense":"false","DoubleThreat":"false","PreemptiveDefense":"false"}}
```

ready 応答に `acceptedOptions` として実効設定を返します。対局側は適用確認後に開始し、棋譜に設定を保存します。従来の options を省略するクライアントでも動作します。各対局の黒白は別プロセスなので、設定を共有しません。

### 一手勝ちの On／Off

将棋の「一手詰め」に相当する、一手で五連を完成させる手の優先探索は、既存の `ImmediateWin` です。既定は `true`（On）。黒は合法なちょうど五連、白は五連以上になる手を盤全体から探します。ゲームオアシスのエントリーのエンジン・オプションに `ImmediateWin` を指定し、値を `true` または `false` にします。

`false`（Off）はこの優先探索を止めます。勝ち手を候補から除外する指定ではないため、通常の候補選択などで偶然その手を選び、勝つことはあります。`random-move=true` の場合は戦術探索より先にランダム選択するため、`ImmediateWin=true` でも勝ち手の優先は働きません。一手勝ちだけの効果を比べる場合は他の戦術機能と `random-move` を無効にします。

初期設定の「Silicone 2 / 即勝ち」は一手勝ち優先が On、「Silicone 1 / 合法手のみ」は Off です。「Silicone 9 / 即勝ち無効」も Off ですが、受けや両狙いなどは有効なので、初心者向けの強さを保証する設定ではありません。

「人間が見逃しやすい一手勝ちだけを見逃す」は研究課題です。形の分かりやすさをどう分類するか、同じ条件で再現できる見逃し方、初心者との対局での評価を検討します。現状の On／Off にはこの区別はありません。

実行中のリーグを変更せず、配置済みの本体を別プロセスで確認できます。黒の伸ばす五連と白の中抜き五連について On／Off の適用確認と選択回数を表示します。Off の回数は乱数で変わります。

```powershell
./scripts/Test-ImmediateWin.ps1 -EnginePath '配置先/KifuwarabeRenjuSilicone.exe'
```

`ContinuousFour` を `true` にすると、即勝ち・即負け防御・両狙いに続いて、四を続ける勝ち筋を読みます。既定値は `false` です。指定すると `acceptedOptions` に実効値が表示されます。 `PreemptiveDefense` も有効なら、優先する勝ち筋がないときに相手の短い連四を防げる手も調べます。探索時間の上限に達した候補は防御の根拠にしません。 四を二度続けた先で、黒の唯一の受けが禁手になる場合も読みます。黒が戦術で着手を選べなかった場合は、候補が次の受けを禁手に変えると分かり、別の手で短い勝ち筋を防げると確認したときだけ候補を差し替えます。

作戦#4 [三手で勝てる四を、二度の四より先に選ぶ](https://warabenture.com/renju/tactics/4/) は PreferShortContinuousFour（既定 false）。ContinuousFour の攻め探索で、五手勝ちを保持しつつ三手勝ちを先に選べる場合に採用。2026-12-19 試作DLL F661372A…1DEC、105根315合法、旧とオフの証明31件一致・変更はランダム候補のみ、変形8対称で3手勝ち3/8→8/8、16局全白勝ち。ソース反映、実配備保留。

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

作戦#5 [四を五度まで続けて、長い強制勝ちを探す](https://warabenture.com/renju/tactics/5/) は ExtendContinuousFour（既定 false、ContinuousFour オン時に有効）。2026-12-19、DLL F098061BC71D1CB4D28E1DC763A553DCE43821564F8F7EDCF6533B12D1416D82。8検討根64対称で長い連四の証明初手オン56/64、旧オフ0/64・新オフ2/64（代替乱数）。354応答と末端12290合法応手を照合、16比較オフ4黒勝2白勝10打切り、オン16黒勝（7〜11着手）。90ms共有、守備側探索据置。ソース反映、実配備保留。
