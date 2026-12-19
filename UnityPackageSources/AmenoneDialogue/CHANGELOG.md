# Changelog

## [1.0.4] - 2025-12-11
### Changes
- gon のリポジトリで公開していた版。通知は VitalRouter。この版までの変更はこの CHANGELOG に記録していない


## [2.0.0] - 2026-11-16
### Changes
- 互換性の無い変更: 通知の仕組みを VitalRouter から MessagePipe に置き換えた
  - ライブラリの中の発行は `IAsyncPublisher<T>`、購読は `IAsyncSubscriber<T>`。メッセージの型（`NodeStart`、`NodeEnd`、`DialogueEventMessage` ほか）は VitalRouter の `ICommand` を実装しなくなり、`IDialogueCommand` は無くなった
  - ブローカーの登録は `RootContainerBuilder` の `RegisterDialogueMessaging()` が行う。親のスコープに MessagePipe があればそれを使い、無ければ自分で `RegisterMessagePipe` を呼ぶ。ゲームのスコープで MessagePipe を使う時は、`RegisterMessagePipe` の戻り値の options を `RegisterDialogueMessageBrokers(options)` に渡す
- 互換性の無い変更: Root の組み立ての asmdef の名前を `amenone.gon.rootcontainer` から `amenone.dialogue.root` に変えた（GUID は同じ）
- 互換性の無い変更: 依存が変わった（1.0.4 との比較）
  - 新しく要る: MessagePipe、MessagePipe.VContainer、LitMotionText（`com.amenone.litmotiontext`）、uPools、`com.amenone.unityextension`、Input System、Addressables（`com.unity.localization` が連れてくる物を直接参照する）、NuGet の FastEnum と AutoConstructor、`com.amenone.csharpextension` 0.1.5 以上（`SerializableDictionary<TKey, TValue>`）
  - 要らなくなった: VitalRouter（git パッケージと NuGet の DLL）
  - ソースジェネレータの DLL を同梱しなくなった。1.0.4 はライブラリのフォルダの中に `UnitGenerator.dll` と `View/Amenonegames.AutoComponentProperty.dll` を置いていた。2.0.0 は AutoComponentProperty だけを使い（利用側で入れる）、UnitGenerator は使わない
- 辞書の型は `com.amenone.csharpextension` の `SerializableDictionary<TKey, TValue>`（`key` と `value` の組のリスト `pairs` で保存する）を使う（`TextVisualizePrefabIndex` の `SerializableDicGameObjPerTextVisualizeTag`、`OptionDictionary`）。Asset Store の有償アセットは要らない。1.0.4 より後の未公開の版は SerializableDictionary Pro を使っていたので、その形で保存したアセットは YAML の書き換えが要る（README の「7. 旧版からの上げ方」）
- ScriptableObject の作成メニューを足した: 「Amenone Dialogue/Create Option Dictionary」（`OptionDictionary`）、「Amenone Dialogue/TextVisualizeTagPrefabIndex」（`TextVisualizePrefabIndex`）
- 文字の演出を足した: 台詞の中の `<Twist>…</Twist>` のようなタグ（`TextVisualizeTag`）で、1 文字ずつの出方（Fall、Twist、Glitch、Melt、Sticky など約 25 種）を選べる。改行の `<br>` を扱う
- View の組み立てに `TextVisualizePrefabIndex` が要るようになった。Sticky の演出のために `StickyPullSettings` とポインタの位置を読む部品を足した
- ゲームの側から足す口として `LineDisplayExtensions`（Root に 1 つ）を足した: 台詞のタグの名前の追加、文字の演出（`IMarkupCharShowAnimator`）の追加、台詞と選択肢を表示の前に加工する `ILineViewContextProcessor` / `IOptionViewContextProcessor`、文字の長さと間隔（`LineCharTiming`）、LitMotion のスケジューラー
- 選択肢の `IsAvailable`（Yarn の条件）を表示の側まで渡すようにした（`LogicOptionData.IsAvailable`、`OptionViewData.IsAvailable`）。`LineViewContext` に Yarn の行 ID（`LineId`）を載せた
- 好きな場面から始められるようにした: `IDialogueStartable.Start(string nodeName)`、`IDialogueNodeLookup.NodeExists`。`LogicContainerBuilder` の `startsAutomatically` を外すと、組み立ての後に自動で `START` から始めなくなる
- 台本の変数を書く `IDialogueVariableWriter` を足した
- 命令の省略できる引数を扱うようにした: 登録したメソッドの引数に省略時の値があれば、台本で省いた引数をその値で埋める（`CommandDispatcher`）
- 選択肢の `Focus` / `UnFocus` で、`OptionViewBase` の UnityEvent（`focused` / `unfocused`）を呼ぶようにした
- 会話を始めるたびに `DialogueException`（No node has been selected）が起きていたのを直した。`DialogueHolder.Start` はノードを決めてから `StartDialogue` を発行し、最初の `Continue` は状態機械に任せる。1.0.4 も同じ順序だったが、例外は表に出ていなかった。Presenter の状態機械を組まずに `Start` を呼んでいた場合は、台本が自動では進まなくなる
- EditMode テストを足した（Logic 11 件、通知 22 件、View 2 件）


## [2.0.1] - 2026-11-17
### Changes
- 対話のスコープを破棄するたびに `ObjectDisposedException`（The semaphore has been disposed）がログに出る事があったのを直した。`NodeEnd` の購読の中でスコープを破棄するなど、状態の処理が走っている間に `DialogueStateQueue` が破棄されると、その処理が終わる時に起きていた。破棄の時に実行中だった処理は例外を出さずに終わり、順番を待っていた処理は実行されない
- 上の直しを守る EditMode テストを 8 件足した（`DialogueStateQueueTest`。通知のテストのアセンブリは計 30 件、ライブラリ全体で 43 件）
- README に、署名の無いパッケージの信頼度（Untrusted）の確認の画面で自動の取り込みが止まる事を書いた


## [2.0.2] - 2026-11-17
### Changes
- 動きの変更: 対話のスコープを破棄すると、実行中の状態の処理（行の表示の演出の待ちなど）は、受けた token のキャンセルで止まるようにした。2.0.1 は最後まで走り、破棄済みの View に触る事があった
  - `CancellationTokenHolder`（`ITokenGettable` の実装。Root に 1 つ）が `CancellationTokenSource` を持ち、Root のスコープの破棄でキャンセルされる token を返すようになった。2.0.1 までは、キャンセルされない token（`default`）を返していた
  - `DialogueStateQueue` は、実行する処理に「呼び出し側の token・Root の token・キュー自身の破棄」のどれかでキャンセルされる token を渡す。状態の処理（`DialogueStateHandlerBase` の `OnEnterState`）が受ける token はこれになった
  - token を見ない処理は止まらない（README の「8. 既知の制限と未確認の事」）。順番を待っていた処理を実行しない事と、破棄の後の `EnqueueAsync` が `ObjectDisposedException` になる事は 2.0.1 と同じ
  - 順番が来た時に、渡す token がもうキャンセルされていれば（キューの破棄・Root の token・呼び出し側の token のどれでも）、処理を実行しない。`UniTask` を返す版は正常に終わり、`UniTask<T>` を返す版は `OperationCanceledException` になる。状態の処理では、`StateHolder.Transition` も呼ばれない
  - キャンセルで止まった時に、エラーのログは出ない。`Publish`（待たない発行）と `PublishAsync` のどちらから入った処理でも同じ
  - `PublishAsync` を `await` している側には、キャンセルで止まった時に `OperationCanceledException` が届く。2.0.1 では正常に終わっていた。エラーのログは出ない
  - `DialogueStateQueue` を自分でコンテナに登録している場合は、`ITokenGettable` も解決できるようにする（VContainer は `[Inject]` の付いた `ITokenGettable` を受けるコンストラクタを選ぶ）。`RootContainerBuilder` の子孫なら登録済み
- 動きの変更: 命令に token を渡すようにした。登録したメソッドの `CancellationToken` 型の引数（位置は問わない）に、状態の処理の token が入る。台本の側は引数が増えない（引数の数の検査、省略時の値、エラーの文の数は `CancellationToken` を除いて数える）。`[YarnCommand]` のメソッドでも `RegisterCommandHandler` のラムダ（`Func<float, CancellationToken, UniTask>` など）でも同じ。`CancellationToken` を受けない命令は今までどおり動く
  - token のキャンセルで命令が止まった時（`OperationCanceledException`）は、エラーのログを出さずに `DispatchCommandAsync` からキャンセルとして抜ける。同期のメソッドが投げて `TargetInvocationException` に包まれた物も同じ。token がキャンセルされていない時の例外は、今までどおりエラーのログに出して握る
  - token を見ない命令は最後まで走るが、終わった時に token がキャンセル済みなら `DispatchCommandAsync` は `OperationCanceledException` で抜け、`CommandExecuteFinish` を発行しない（次の状態へ進まない）
  - `<<wait>>`（`DefaultYarnCommands.Wait`）は token のキャンセルで止まる。引数は `Wait(float seconds, CancellationToken token = default)` になった
- `DialogueStateQueue` と `CancellationTokenHolder` の `Dispose` は、`Cancel()` が例外を出しても `CancellationTokenSource` を破棄する
- `UniyLocalizationLineProvider.RefreshLocale` は、キャンセルで止まった時も読み込み中の印を戻す（2.0.1 は印が残り、`GetDialogueLine` が待ち続けていた）
- `DialogueStateQueue` に、token を受け取る処理を積む `EnqueueAsync(Func<CancellationToken, UniTask>, CancellationToken)` と `<T>` 版を足した。`Func<UniTask>` を受ける今までの口も残している。コンストラクタは、`ITokenGettable` を受ける物（VContainer はこちらを使う）と、引数なしの物（キューの破棄と呼び出し側の token だけで止まる）がある
- Presenter の asmdef（`amenone.dialogue.presenter`）が `amenone.dialogue.rootAbstract` を参照するようになった。通知のテストの asmdef（`amenone.dialogue.messaging.tests`）も同じ
- `UniyLocalizationLineProvider.Initialize` は、Root のスコープの破棄で止まった時のキャンセルを、未処理の例外としてログに出さない
- README の「6. ゲーム側からの拡張点」に、送りと早送りをゲームのコードから起こす方法を書いた
- 決まりを足した: MessagePipe の購読（subscriber 系の interface を受け取る事）は Presenter のアセンブリ（`amenone.dialogue.presenter`）だけで行う。発行は縛らない。ライブラリの中は `SubscriberLocationTest` が、Presenter 以外のアセンブリの型がコンストラクタの引数・`[Inject]` のメソッドの引数・フィールド・プロパティで subscriber を持たない事を確かめる（README の「6. ゲーム側からの拡張点」）
- EditMode テストを 50 件足した（`CancellationTokenHolderTest` 5、`DialogueStateQueueCancellationTest` 16、`DialogueStateHandlerCancellationTest` 5、`CommandRunningHandlerCancellationTest` 3、`SubscriberLocationTest` 3、`CommandDispatcherCancellationTest` 18。Logic のテストのアセンブリは計 29 件、通知のテストのアセンブリは計 62 件、ライブラリ全体で 93 件）


## [2.1.0] - 2026-11-17
### Changes
- 失敗の通知 `DialogueFailed`（`LogicAbstract`）を足した。`DialogueHolder.Continue` の中で Yarn の VM が例外を出した時（`<<jump>>` 先のノードが無いなど）に、例外をログに出してから 1 度発行する。今までは例外が状態の処理の外へ抜け、`NodeEnd` も届かずに対話が止まったままになり、ゲームの側が気づく口が無かった
  - 発行した後の対話は止まったまま。続けるかどうかはゲームの側が決める（`IDialogueStartable.Start` で始め直すか、閉じる）。`Stop` を呼んだ後に `Start` で別のノードを始め直せる（その最初の行が届き、`DialogueFailed` は増えない事をテストで確かめている）
  - 命令（`CommandDispatcher`）の例外は今までどおりエラーのログに出して握り、対話は次へ進む。`DialogueFailed` は出ない
  - `RegisterDialogueMessageBrokers` が `DialogueFailed` のブローカーも登録する。`RegisterDialogueMessageBrokers` を使わずにブローカーを自分で登録している場合は、`DialogueFailed` の登録も要る
- 互換性の無い変更: `DialogueHolder` のコンストラクタの引数に `IAsyncPublisher<DialogueFailed>` が増えた（`eventPublisher` と `TokenGettable` の間）。コンテナ（`LogicContainerBuilder`）に作らせている場合は直しは要らない。自分で `new` している場合は引数を足す
- EditMode テストを 3 件足した（`DialogueHolderTest`。Logic のテストのアセンブリは計 32 件、ライブラリ全体で 96 件）


## [2.1.1] - 2026-11-18
### Changes
- `<<wait>>` を `[YarnCommand]` でなく `RegisterCommandHandler` で登録するようにした（`DefaultYarnCommands.RegisterTo`）。Yarn Spinner for Unity のソースジェネレータは、名前が `YarnCommandAttribute` の属性を付けたメソッドから言語サーバー用の命令の一覧（`ProjectSettings/Packages/dev.yarnspinner/<アセンブリ名>-generated.ysls.json`）を作り、2.0.2 で `Wait` に足した `CancellationToken` の引数を Yarn の型でないと見て、`wait` を `containsErrors: true` にしていた（コンパイルの警告 `YS1011`）。`amenone.dialogue.logic` の一覧には `wait` が載らなくなる。台本の書き方（`<<wait 1>>`）と、token のキャンセルで止まる動きは変わらない
- 互換性の注意: `DefaultYarnCommands.Wait` の署名は変わらないが、属性が外れたので、`RegisterCommandsFromInstance(new DefaultYarnCommands())` では `wait` が登録されなくなった。自分でそう登録している場合は `new DefaultYarnCommands().RegisterTo(dispatcher)` に替える。`LogicContainerBuilder` に作らせている場合は直しは要らない
- README の「6. ゲーム側からの拡張点」に、token を受ける命令で一覧をきれいに保つ書き方を、「8. 既知の制限と未確認の事」に、一覧が作られる仕組みと、テストのアセンブリの一覧（`amenone.dialogue.logic.tests-generated.ysls.json`）が作られる事を書いた


## [2.2.0] - 2026-11-30
### Changes
- `amenone.dialogue.view.abstract` の asmdef から `com.amenone.vcontainerextensions` の参照を外した。ライブラリは `com.amenone.vcontainerextensions` の型を使っていなかった
- 互換性の無い変更: `com.amenone.nullobjectgenerator` が要る。対象は Unity 6 以降。Unity 2022.3 のプロジェクトは 2.1.1 に留まる
- 互換性の無い変更: `com.amenone.autocomponentproperty`（タグ `autocomponentproperty/2.0.0`。対象は Unity 6 以降）が要る。`LineView` と `OptionViewBase` の `[CompoProp]` はこれが受ける。`Assets/` に置いていた `Amenonegames.AutoComponentProperty.dll` は `.meta` ごと消す。両方あると、属性が二重に定義されて `error CS0101` などでコンパイルが止まる（`[CompoProp]` を使っていないアセンブリでも止まる）。ライブラリのコードと、生成されるプロパティの名前は変わらない
- 互換性の無い変更: Yarn の命令 `set_active` と `destroy`（`DefaultYarnCommands`）を外した。台本で使っている場合は、ゲームの側で同じ命令を登録する（README の「6. ゲーム側からの拡張点」の「命令の登録」）。上書きで上げた場合、`DefaultYarnCommands.cs` は置き換わるので消し残しは無い
- 依存の変更: `com.amenone.vcontainerextensions` は要らなくなった。`IContinueActivatable` の `[InterfaceToNullObj]` は、新しく要る `com.amenone.nullobjectgenerator`（タグ `nullobjectgenerator/2.0.1`。対象は Unity 6 以降。入れるだけで全アセンブリで動き、asmdef の参照は要らない）が受ける。今までは `com.amenone.vcontainerextensions` に同梱のジェネレーターの DLL が受けていた
- 上げ方: `Packages/manifest.json` に `com.amenone.nullobjectgenerator` と `com.amenone.autocomponentproperty` を足し、`Assets/` の下の `Amenonegames.AutoComponentProperty.dll` と `.meta` を消す。`com.amenone.vcontainerextensions` は、ゲームのコードが使っていなければ外してよい。使っているなら 0.2.0 以降に上げる（0.2.0 より前は古いジェネレーターの DLL を同梱していて、`com.amenone.nullobjectgenerator` と一緒に入れると、属性が二重に定義されて `error CS0101` などでコンパイルが止まる）。手順は README の「7. 旧版からの上げ方」の「2.1.x から 2.2.0 へ」
- 依存の差し替えでコードの動きは変わらない。生成される `ITextFeedButtonActivatableAsNullObj` と `ITextFastForwardButtonActivatableAsNullObj` の名前と名前空間（`ViewAbstract`）も 2.1.1 と同じ
- コンパイル警告（CS8632、CS4014、YS1011）を消した。動きは変わらない

## [2.2.1] - 2026-11-30
### Changes
- README の `com.amenone.nullobjectgenerator` の固定先を、タグ `nullobjectgenerator/2.0.1` から `nullobjectgenerator/2.0.2` に変えた。2.0.2 は、名前空間を C# のキーワードで書いた型（`namespace @event` など）に `[InterfaceToNullObj]` を付けると、ジェネレーター全体が止まる不具合（CS8785）を直した版。ライブラリのコードは 2.2.0 と同じで、ライブラリ自体は 2.0.1 でも動く。2.2.0 を入れたプロジェクトは、manifest の行のタグを書き換えるだけでよい

## [2.2.2] - 2026-12-01
### Changes
- 同じスコープで 2 つ目の会話を始められなかったのを直した。会話が最後まで進んだ後も、`DialogueHolder.Stop()` を呼んだ後も、状態が `DialogueStop` に戻らず、次の `Start` の `StartDialogue` が状態機械に弾かれていた（`StopDialogue` を発行する所が無かった）。2.1.0 で書いた「`Stop` を呼んだ後に `Start` で別のノードを始め直せる」動きは、標準の Presenter では実際には働いていなかった（そのテストは状態機械を通さずに `Continue` を呼んでいた）。2.2.2 で直した
  - 会話が最後まで進むと（`Dialogue.DialogueCompleteHandler`）、`StopDialogue` を発行してから `NodeEnd` を発行する。`NodeEnd` を受けた時には、状態はもう `DialogueStop` に戻っていて、その購読の中から次の `Start` を呼べる
  - `DialogueHolder.Stop()` は、`StopDialogue` を発行してから Yarn の対話を止める。Yarn の `Stop` は `DialogueCompleteHandler` を呼ぶので、会話の途中で止めた時も `NodeEnd` が 1 度届く。`StopDialogue` はどの状態からでも `DialogueStop` へ移る
  - `StopDialogueHandler` は、`DialogueStateQueue` の順番を待たずに `DialogueStop` へ移る。実行中だった状態の処理と順番を待っていた処理は、受けた token のキャンセルで止まる（`DialogueStateQueue.CancelEnqueuedActions` を足した）。止めた後に遅れて届いた通知（`LineVisualizeFinish` など）は、キャンセル済みの token を持つので次の会話の状態を変えない。続けて、入力を `NoAction` にしてから、出ている選択肢を消す。キャンセルの途中で例外が出ても、この後始末までは進む
  - `InputSwitchPresenter` は、キャンセル済みの token で届いた `InputStateMessage` を無視する。止めた後に古い処理から届いた入力の状態で、ボタンが戻らない
  - `OptionDistributor.DistributeOptionAsync` は、token がキャンセル済みなら選択肢を出さない。View の `Activate` を待った後にキャンセル済みなら、その呼び出しで出した選択肢だけを消す（止めた側の消去が先に走っていても消し直し、後から始めた会話の選択肢は消さない）。`Activate` と `Clear` が返す `UniTask` を待つようにした（今までは捨てていた）。`OptionViewBase.Clear` は、もう消えた View に呼ばれても何もしない
  - `SelectedOptionHandler` は、選択肢を消している間に止められた時、選んだ番号を Yarn へ渡さない
  - 状態が `DialogueStop` でない時の `DialogueHolder.Start` は、警告のログを出して何もしない。今までは状態機械に弾かれる前に Yarn のノードだけが切り替わっていた
  - `NodeEnd` の購読の中（Yarn の `Continue` や `Stop` の呼び出しの中）で呼んだ `DialogueHolder.Start` は、一番外側の Yarn の呼び出しから戻った後にノードを切り替えて `StartDialogue` を発行する。Yarn の呼び出しの中で `SetNode` すると、次のノードの最初の行が飛んでいた。待っている間の 2 つ目の `Start` は警告のログを出して無視する。Yarn の呼び出しが例外を出した時と `Stop()` を呼んだ時は、待っている `Start` を捨てる。待っていた `Start` が失敗した時は、例外をログに出して `DialogueFailed` を発行する
  - 止まっている時（`DialogueStop` で、`Start` した会話がまだ動き出していない時を除く）の `DialogueHolder.Stop()` は何もしない。Yarn の `Stop` は止まっている時も `DialogueCompleteHandler` を呼ぶので、続けて 2 度呼ぶと `NodeEnd` が 2 度出ていた
- 選べない選択肢（`OptionViewData.IsAvailable` が false）が選べたのを直した。`OptionViewBase` は出すが、押しても選択を通知しない。同じ GameObject に uGUI の `Selectable`（`Button` など）があれば、`interactable` を選べるかどうかに合わせて上書きする。派生クラスは `ApplyAvailability(bool isAvailable)`（virtual。`Activate` の中で呼ばれる）を上書きして見た目を変えられる
- 選択肢のタグの置き場所（`OptionRoot`）が無い時、その選択肢を黙って捨てていたのを直した。`key` が `Default` の `OptionRoot` に出し、それも無ければ警告のログを出す。README の `OptionDictionary` の説明（置き場所の対応に使うと読めた）を、ライブラリが使っていない事に直した。`OptionDictionary` と `OptionDictionaryAsset` の型は残している
- 命令の引数の数値（`int`、`float`）を、実行環境のカルチャによらず読むようにした（`CultureInfo.InvariantCulture`）。今までは、たとえば `de-DE` で `<<wait 0.5>>` の `.` が桁区切りと読まれ、5 秒になっていた。`1,000` のような桁区切りは読まなくなった（読めない引数として、今までの解析の失敗と同じくエラーのログを出し、命令を呼ばない）
- 互換性の無い変更: `DialogueFactory` のコンストラクタの引数に `IAsyncPublisher<DialogueEventMessage>` が増えた（`nodeEndPublisher` と `variableStorage` の間）。`DialogueHolder` のコンストラクタの引数の最後に `IDialogueStateHolder` が増えた。`StopDialogueHandler` のコンストラクタの引数に `IAsyncPublisher<InputStateMessage>` と `IOptionDistributable` が増えた。コンテナ（`LogicContainerBuilder`、`PresenterContainerBuilder`）に作らせている場合は直しは要らない。自分で `new` している場合は引数を足す
- 互換性の注意: `DialogueStateHandlerBase.HandleAsync(CancellationToken)` を virtual にした。`IOptionDistributable` を自分で実装している場合、止めた時の `ClearOptionsAsync` の `selectedIndex` には、どれも選ばれていない事を表す `-1` が来る。`IOptionView.Activate` に時間のかかる演出を書いている場合、`DistributeOptionAsync` はその完了を待ってから戻るようになった
- View のテストの asmdef（`amenone.dialogue.view.tests`）が `amenone.dialogue.view.abstract` と UniTask を参照するようになった
- EditMode テストを 35 件足した（`DialogueRestartTest` 20、`CommandDispatcherTest` 2、`StopDialogueCancellationTest` 5、`StopAndRestartIntegrationTest` 2、`OptionDistributorTest` 6。Logic のテストのアセンブリは計 54 件、通知のテストのアセンブリは計 69 件、View のテストのアセンブリは計 8 件、ライブラリ全体で 131 件）

## [2.2.3] - 2026-12-01
### Changes
- README の `com.amenone.autocomponentproperty` の固定先を、タグ `autocomponentproperty/2.0.0` から `autocomponentproperty/2.0.1` に変えた。2.0.1 は、生成コードが `GetComponent<T>()` などをレシーバー無しで呼んでいたため、型や基底クラスが同じ名前のメソッドを隠したり多重定義したりしていると Unity の物でなくそちらを呼んでいた不具合を直した版（`((global::UnityEngine.Component)this).GetComponent<T>()` の形で呼ぶ）。ライブラリのコードは 2.2.2 と同じで、互換性の無い変更は無い。ライブラリの型は取得のメソッドを隠していないので、ライブラリ自体は 2.0.0 でも同じに動く。2.2.2 を入れたプロジェクトは、manifest の行のタグを書き換えるだけでよく、`.unitypackage` を入れ直さなくてよい


## [3.0.0] - 2026-12-20
### Changes
- 互換性の無い変更: Yarn Spinner 3.3.0 以上が要る。3.2 以前とは両対応しない（3.2 以前では `Logic` がコンパイルできない）
- Yarn 3.3 のコアの変化に合わせた: 3.2 までの VM は、行・選択肢・命令を出した後 `Dialogue.Continue()` が呼ばれるまで止まっていた。3.3 の VM は `IDialogueResponder` の `HandleLine` / `HandleOptions` / `HandleCommand` が返す `ValueTask` を `await` し、終わると自分で次へ進む。`Continue()`、`SetSelectedOption()`、`LineHandler` などのデリゲート、`SetProgram()`、`Library` は無くなり、`Start` は会話が終わるか止められるまで返らない 1 本のタスクになった
  - `Logic` に `YarnDialogueStepper`（`IDialogueResponder` の実装）を足し、`Yarn.Dialogue` に触るのをここだけにした。行・選択肢・命令が来ると、今までと同じメッセージを発行して、合図を待つタスクを返す。`DialogueHolder.Continue()`（状態機械が `VMRunning` に入った時に呼ぶ物）がそのタスクを完了させる。選択肢は、`NotifyOptionSelected` で受けた番号を `HandleOptions` の戻り値にする
  - 最初の `Continue()` で会話のタスクを走らせ始める。ノードは `Start` の中で決める（`NodeStart` が `StartDialogue` より先に届く順は 2.2.3 と同じ）
  - 待ちは同じスレッドで完了させるので、`Continue()` から戻るまでに VM は次の行・選択肢・命令・終わりまで進み、次のメッセージが発行されている（2.2.3 と同じ）。ただし、Unity のメインスレッドの `SynchronizationContext` と違う所（別のスレッド、`CancellationToken.Register` の処理の中など）から呼ぶと、続きは次のフレームに回る（README の「8. 既知の制限と未確認の事」）
  - `Stop()` は、待ちを例外でなく通常の完了で返す（選択肢は `Dialogue.NoOptionSelected`）。VM は待ちが例外で終わると `HandleDialogueComplete` を呼ばずに抜けるため。`StopDialogue` を `NodeEnd` より先に発行する順、止まっている時の `Stop()` が何も発行しない事、`NodeEnd` が 1 度だけ届く事は 2.2.3 と同じ
  - `NodeEnd` の購読の中で呼んだ `Start` は、会話のタスクが終わり切ってから始める（2.2.3 は Yarn の呼び出しから戻ってから始めていた）
  - 台本の誤りで VM が投げた時は、2.2.3 と同じく例外をログに出して `DialogueFailed` を発行する。会話のタスクの例外は `DialogueHolder` が受ける
  - スコープの破棄（`YarnDialogueStepper` の `Dispose`）と Root の token のキャンセルで、待ちを完了させて会話のタスクを終わらせる。この時は `StopDialogue` と `NodeEnd` を発行しない。破棄の後の `Start`、`Continue`、`Stop`、`NotifyOptionSelected` は何もしない
- 互換性の無い変更: `IDialogueFactory.Create()` が返す `Yarn.Dialogue` は、メッセージを発行しなくなった（`Responder` を持たず、`Program` だけを設定する）。`DialogueFactory` のコンストラクタは `IVariableStorage` と `YarnProject` だけを受ける
- 互換性の無い変更: `DialogueHolder` のコンストラクタは `IDialogueFactory` の代わりに `YarnDialogueStepper` を受ける。`ActionRegistration` のコンストラクタは `Yarn.Dialogue` の代わりに `DialogueFunctionLibrary` を受ける。`LogicContainerBuilder` を使っていれば、利用側の作業は要らない。自分で登録している時は、`YarnDialogueStepper` と `DialogueFunctionLibrary` を Singleton で登録する
- 動きの変更: 待っている物の無い時の `Continue()`（止まっている時、始める前など）と、選択肢を選ばずに呼んだ `Continue()` は、警告のログを出して何もしない。2.2.3 は Yarn が例外を投げ、`DialogueFailed` が届いていた。待っている物の無い時の `NotifyOptionSelected` も警告を出して何もしない。前の会話の `Continue` や選んだ番号が、次の会話を進めたり選んだりする事は無い
- 動きの変更: 今出している選択肢に無い ID を `NotifyOptionSelected` に渡すと、警告のログを出して無視する。その後に出している ID を選べば進む。2.2.3 は Yarn 3.2.8 の `Dialogue.SetSelectedOption` をそのまま呼んでいた。Yarn 3.2.8 の DLL（`VirtualMachine.SetSelectedOption` と、付属の `YarnSpinner.xml`）では、この時 `ArgumentOutOfRangeException`（`{0} is not a valid option ID`）を投げ、`DialogueHolder` は受けないので、`NotifyOptionSelected` を呼んだ側へ例外が出ていた。3.0.0 は、選択肢を待っている間に `NotifyOptionSelected` を 2 度呼ぶと、後の方が効く
- 台本の関数: `IActionRegistration.AddFunction` で登録した関数は、`DialogueFunctionLibrary` に入り、`YarnDialogueStepper` の `CanCallFunction` / `InvokeFunction` で呼ばれる。引数は `Convert.ChangeType` で登録したデリゲートの引数の型に変える（`int`・`float`・`bool`・`string` を確かめた）。同じ名前で登録し直すと置き換わる。引数の数が合わない時、引数を変えられない時、戻り値が `IConvertible` でない時は、関数の名前を入れた例外になり、会話は `DialogueFailed` で止まる。関数の中の例外も同じく `DialogueFailed` になり、その後 `Stop` してから `Start` できる。`RemoveFunction` の後に台本から呼ぶと、Yarn の VM が関数の名前を入れた例外を投げ、`DialogueFailed` になる。`visited` と `visited_count` は Yarn 3.3 では対話を動かす側が答える決まりなので、`YarnDialogueStepper` が答える。`round` などの標準の関数は今までどおり Yarn の VM が答える
- 直した: 2.2.3 では `ActionRegistration` が要る `Yarn.Dialogue` がコンテナに無く、`IActionRegistration` を解決できなかった。3.0.0 は `LogicContainerBuilder` の組み立てで解決できる
- 利用側で要る作業: Yarn Spinner を 3.3.0 以上に上げる。Yarn 3.3 からは、宣言の無い関数を台本で使うとコンパイルエラーになる（README の「7. 旧版からの上げ方」の「2.2.x から 3.0.0 へ」）
- テストのアセンブリ（`amenone.dialogue.logic.tests`）の `precompiledReferences` を、Yarn 3.3.2 の DLL の名前に合わせた（`Yarn.Google.Protobuf.dll` → `Google.Protobuf.dll`）
- EditMode テスト: `DialogueFactoryTest` を `YarnDialogueStepperTest` に置き換え（GUID は同じ）、Yarn の `Dialogue` を直に動かしていた確かめを `DialogueHolder` 越しに移した。待ちの途中の `Stop`、選んだ選択肢の先へ進む事、止めた直後の `Start`、登録した関数・標準の関数・`visited`、スコープの破棄と Root の token のキャンセル、前の会話の合図が次の会話に効かない事、出していない選択肢の ID、関数の引数の型・数・戻り値・例外・登録し直し・`RemoveFunction`、`<<jump>>` と `<<detour>>` をまたぐ時の `NodeStart` と `NodeEnd`、待ちの各所（台詞・命令・選択肢・最初の `Continue` の前・VM が投げた後）での破棄、`Dispose` を 2 度呼ぶ事を確かめるテストを足した。`DialogueHolderTest` の、始める前の `Continue` で `DialogueFailed` が届く事を見ていたテストは、無いノードへの `<<jump>>` で確かめる形に替え、始める前の `Continue` は警告だけになる事を確かめるテストを足した（Logic のテストのアセンブリは計 89 件、ライブラリ全体で 166 件）
