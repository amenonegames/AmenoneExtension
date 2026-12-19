# Changelog

## [0.4.0] - 2026-12-19
### Added
- AG0009: Presenter のアセンブリ以外で、VContainer のエントリーポイントの interface（`VContainer.Unity` の `IInitializable`、`IPostInitializable`、`IStartable`、`IPostStartable`、`IAsyncStartable`、`IFixedTickable`、`IPostFixedTickable`、`ITickable`、`IPostTickable`、`ILateTickable`、`IPostLateTickable`、およびそれらを継ぐ自前の interface）を基底の並びに書いたクラスと構造体に出す。診断は interface ごとに 1 件、基底の並びのその interface の位置。Presenter とテストのアセンブリの判定は AG0007 と同じ。エントリーポイントの interface が見つからないアセンブリでは何もしない。`IDisposable` は対象外
- `[AllowEntryPoint("理由")]`: クラスと構造体に付け、その型の AG0009 を許可する。派生の型と入れ子の型には効かない
### Changes
- **上げると既存のコードに新しく警告が出る。** Presenter 以外のアセンブリで `IStartable` や `ITickable` などを実装している型に AG0009 が出る。処理を Presenter のエントリーポイントから呼ぶように直すか、`[AllowEntryPoint("理由")]` を付けるか、`<アセンブリ名>.ruleset` で AG0009 を `Action="None"` にする。`#pragma warning disable AG0009` は AG0005 になる
- AG0004: 理由の検査の対象に `[AllowEntryPoint]` を足した
- AG0005: 対象の ID に AG0009 を足した。診断文の、許可の属性がある規則の列挙に AG0009 と `[AllowEntryPoint]` を足した
- `AGENT_GUIDE.md`: 3 章の手順 4 と 7、6 章（Presenter だけがエントリーポイントを実装する事、`[AllowEntryPoint]` を付けてよい所）、7 章の時計の入口、8 章の「代わりに…から呼ぶ」の文、9 章の一覧と ruleset の列挙を AG0009 に合わせた
- README の入れ方: URL の末尾のタグを `#architectureguard/0.4.0` にした

## [0.3.3] - 2026-12-01
### Changes
- **パッチ版だが、上げると既存のコードに新しく警告が出る事がある。** 次の 2 つで、どちらも既定の重大度は Warning。ルールセットなどで警告をエラーにしているプロジェクトでは、ビルドが止まる事がある
  - `Time.timeAsRational` を読むコードに AG0001 が出る。時計から取るように直すか、`[AllowUnityTime("理由")]` を付ける。アセンブリ丸ごと外すなら、`<アセンブリ名>.ruleset` で AG0001 を `Action="None"` にできる（AG0001 は設定で重大度を変えられる）。`#pragma warning disable AG0001` は AG0005 になるので使えない
  - `[SuppressMessage(category: "…", "AG0001")]` のように、名前付きの引数と位置指定の引数を混ぜてこのパッケージの ID を書いた抑制に AG0005 が出る。AG0005 は `NotConfigurable` なので、ルールセットや `.editorconfig` では重大度を変えられず、外せない。`[SuppressMessage]` をやめ、抑えていた診断を直すか、許可の属性（AG0001〜AG0003）かアセンブリ単位のルールセット（AG0006〜AG0008）に書き換える。警告をエラーにする設定が AG0005 にも当たるかは確かめていない
- README の入れ方: URL の末尾にタグ `#architectureguard/0.3.3` を付けた。このパッケージは main には無くブランチ `architectureguard` にあり、タグで版を固定して入れる事を書いた。以前の README の、タグの無い URL では入らない
- AG0008: 診断文の「注入と前回値の扱いは基底に任せます」を直した。`com.amenone.ecsbridge` の `PublishSystem<TPublisher>` は前回値を持たないので、publisher の注入は基底が受け、注入の時の前回値の扱いは `OnPublisherInjected()` に、値が変わった時だけ発行する判定は `PublishChanges()` に派生が書く、とした。README の規則ごとの理由と `AGENT_GUIDE.md` の 8 章も同じように直した
- AG0008: 生成コードのファイルにある partial の宣言だけが publisher を受け取っている型には出さないようにした。以前は、手で書いた側のクラス名に出していた
- AG0005: `[SuppressMessage(category: "…", "AG0001")]` のように、名前付きの引数の後ろに位置指定の CheckId を書いた物を見逃していたのを直した
- AG0001: 読み取りの対象に `Time.timeAsRational` を足した
- README: 名前空間まで同じ自前の型（自前の `UnityEngine.Time` など）は対象のライブラリの型と区別できず、規則が当たる事を書いた。文書を写す口が、写し先にある違う中身のファイルを確かめずに上書きする事と、写し先をパッケージの文書へのリンクにしない事を書いた
- `AGENT_GUIDE.md` の 8 章: ecsbridge 0.3.2 の `DefaultWorldSingleton<T>` に合わせ、メインスレッドから呼ぶ事、`IEnableableComponent` には使えない事、`Read()` が値の無い時と 2 つ以上ある時に例外になる事、`Read()` / `Write()` がジョブの完了を待つ事を書いた

## [0.3.2] - 2026-11-27
### Changes
- パッケージの直下に `LICENSE.md`（MIT。リポジトリの `LICENSE` と同じ文面）を足した。git の URL（`?path=`）で入れると、リポジトリの直下の `LICENSE` は届かないため。README にライセンスの節を足した
- Analyzer の DLL をビルドし直し、DLL に埋まっていたビルド時のパス（pdb のパス）を消した。Analyzer の規則は変えていない
- 以前の版の DLL にはビルド時のパスが含まれる

## [0.3.1] - 2026-11-27
### Changes
- 文書だけを直した。Analyzer の規則は変えていない
- 適用の範囲: Unity は Analyzer を、`amenone.architectureguard` を間接に参照するアセンブリ（テスト、Editor、`autoReferenced` の asmdef を通した Assembly-CSharp を含む）にも当てる。README の冒頭と入れ方、`AGENT_GUIDE.md` の 3 章の手順 5・6、9 章の末尾、10 章の表の行をこれに合わせて直した。アセンブリ丸ごと当てない時はアセンブリ単位のルールセットで `Action="None"` にし、メンバーごとの例外は許可の属性で書く、と書いた。AG0005 はルールセットでも外れないので、pragma には抑制する ID を書く（ID を書かない `#pragma warning disable` は AG0005 になる）
- README の「確かめた事」に、適用の範囲、本物のライブラリでの AG0008、`Library/PackageCache` から写せる事を足した
- 読み込み: `AGENTS.md` には文書を読むよう文で書く、を基本にした。`@パス` の取り込みを解くのは Claude Code の `CLAUDE.md` だけ
- 写す口: パッケージを入れた・上げた直後は、1 度コンパイルを通してから呼ぶと書いた
- `AGENT_GUIDE.md` の 3 章: 手順 4 に、Presenter とテストの名前の判定は大文字小文字を区別しない事を書いた。手順 5 を 2 つ（参照を足す、間接の参照で当たる）に分けた。表の View の参照に部品のアセンブリを足し、Editor の拡張の行を足した
- `AGENT_GUIDE.md` の 10 章: 当面残す警告を、別の表（規則 / 件数 / 所 / 残す期限）にした

## [0.3.0] - 2026-11-19
### Changes
- AG0008: MessagePipe の発行の interface を受け取る ECS の System（`SystemBase` の派生と `ISystem` の実装）が、`com.amenone.ecsbridge` の `PublishSystem<TPublisher>` を継いでいない。`PublishSystem<TPublisher>` が見つからないアセンブリでは何もしない。テストのアセンブリは AG0007 と同じ判定で対象外
- AG0005: 対象の ID に AG0008 を足した。診断文の、属性の無い規則の列挙を AG0006〜AG0008 にした
- エージェント向けの設計の指示の文書 `AGENT_GUIDE.md` を同梱した
- Editor だけのアセンブリ `amenone.architectureguard.editor` を足した。メニュー `Tools/Amenone/ArchitectureGuard/Copy Agent Guide To Project` と `AgentGuide.CopyToProject()` で、文書をプロジェクトの `docs/architectureguard/AGENT_GUIDE.md` へ写す。Editor を開いた時に写しがパッケージの文書と違えば、警告を 1 回出す

## [0.2.0] - 2026-11-18
### Changes
- AG0006: ECS の System の OnUpdate の中での EntityQuery の作成
- AG0007: Presenter 以外のアセンブリでの MessagePipe の購読の interface の受け取り
- AG0007 の Presenter のアセンブリは、アセンブリ名を `.` `-` `_` で区切った 1 つが `presenter` / `presenters` のもの。区切った 1 つが `test` / `tests` のものと、`UnityEngine.TestRunner` を参照するものはテストとして対象外
- AG0003: 診断文に、そのメッセージを避ける理由（非アクティブな間は Awake / Start が呼ばれない、など）を足した。ID・重大度・対象は変えていない
- AG0005: 対象の ID に AG0006 と AG0007 を足した。診断文の直し方の案内を、許可の属性がある規則（AG0001〜AG0003）は属性で、無い規則（AG0006、AG0007）はアセンブリ単位のルールセットで、と分けた

## [0.1.0] - 2026-11-16
### Changes
- Initial release
- AG0001: timeScale の影響を受ける UnityEngine.Time の読み取りと Time.timeScale への代入
- AG0002: UnityEngine.Time の実時間の読み取り
- AG0003: MonoBehaviour が宣言する Awake / Start / OnDestroy / Update / LateUpdate / FixedUpdate
- AG0004: 許可の属性の理由が不適切
- AG0005: ArchitectureGuard の診断の抑制
