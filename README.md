# WPF AvalonDock MVVM + DI Sample

Dirkster.AvalonDock を MVVM (CommunityToolkit.Mvvm) と DI (Microsoft.Extensions.DependencyInjection) で使うサンプル。

- 上部の水平トグルボタンで、下のドッキングスペースにペインを表示/非表示
  - 「メモ / ドキュメント2」: 中央のドキュメント領域にタブで表示
  - 「エクスプローラー / プロパティ / 出力 / エラー一覧」: 左 / 右 / 下 / 下に表示
  - 「出力」: アプリのログ（NLog）を表で表示。行を複数選んで Ctrl+C（右クリックの「コピー」）でコピー（タブ区切り）。レベル（これ以上を表示）、ロガー（出元。届いたログから一覧を作る）、文字（メッセージ・ロガー名）で絞り込み。警告は橙、エラーは赤。表示数（ためておく件数の上限）は上の「表示数」で変えられ、超えたら古いものから捨てる（初期値は `nlog.config` の `maxCount`、省略時 5000。ログファイルには影響しない）。「ファイルに保存」で今表示しているログ（絞り込み後）をテキストファイルに書き出す。「クリア」で表示しているログを消す。列の縦線はログが少なくて下が空いているところにも引く（`Controls/DataGridColumnLines`。ほかの DataGrid にも `controls:DataGridColumnLines.FillEmptyArea="True"` で付けられる）
    - ログは `ILogService.Write(message, level)`（ロガー名は呼び出し元のファイル名）か、NLog の Logger を直接使って書く。どちらも出力ペインに出る
    - ログの出し先とレベルは `DockSample/nlog.config` で決める（ビルドで実行ファイルの隣にコピーされる。`autoReload` なので、動かしたまま書き換えても反映される）
      - 出力ペイン：`<target xsi:type="View" name="view" maxCount="5000" />`（`ViewLogTarget`。name は `view` のまま。maxCount はためておく件数）
      - ファイル：`%LOCALAPPDATA%\DockSample\logs\日付.log`（Info 以上、7 日分）
      - Visual Studio の出力ウィンドウ：Debug 以上
      - `nlog.config` がない / `view` のターゲットがないときは、全部のログを出力ペインに出す
  - ドキュメントもツールも同じ仕組み（AvalonDock の Anchorable + IsVisible）で扱う
  - ボタンの表示名（`ButtonText`）とタブ/フローティングのタイトル（`Title`）は別々に指定できる
  - ペインの追加は `App.xaml.cs` に `AddSingleton<PaneViewModel>` を1行 + `App.xaml` に DataTemplate
- 上部のボタンの列の右端に、サーバーにつながっているかを表示（丸の色：緑 = 接続中 / 橙 = 接続・つなぎ直しの途中 / 灰 = 切断）。表示をクリックすると、切断していれば接続、つながっていれば切断（接続の途中は押せない）
  - つなぐ URL は設定の「全般」の「Server URL」（初期値 `http://localhost:5080`）
  - サーバーは同じ PC かローカルネットワークにある前提なので、Windows のプロキシの設定があっても、プロキシは通さない
  - サーバーから流れてくる進捗のログは、出力ペインに出る（ロガー「Server」）
  - 接続が切れると自動でつなぎ直し、つながったら接続を申し込み直す。つなぎ直せなければ切断した状態になる
  - 仕組みは `Services/ServerConnectionService.cs`（`IServerConnectionService`）。画面は `Views/ServerConnectionView.xaml`（UserControl。`DataContext` に `ServerConnectionViewModel` を入れて、どこにでも置ける）と `ViewModels/ServerConnectionViewModel.cs`。状態が変わると `StateChanged` が画面のスレッドで呼ばれる
- ペインはドラッグでドッキング位置の変更・フローティングが可能
- タイトルバーは自前（VS Code 風）。`WindowChrome` で OS のタイトルバーを消し、アイコン・メニューバー・タイトル・最小化/最大化/閉じるボタンを同じ1段に置いている（`MainWindow.xaml`）
  - ドラッグで移動・ダブルクリックで最大化・画面端へのスナップは OS の動きのまま
  - タイトルバーに置くボタンやメニューには `WindowChrome.IsHitTestVisibleInChrome="True"` が必要
  - 「表示」メニューからもペインの表示/非表示を切り替えられる
- 「設定」ペイン：中に左タブ（TabStripPlacement=Left）を持つペインの例
  - タブ名は左寄せ、`\n` で改行、幅を超えたら自動折り返し
  - 入力エラーがあるタブに赤い「!」を表示（入力のルールは `OnXxxChanged` にコードで書き、`SetError` で出す）。ツールチップにエラー内容
  - 保存したときから値が変わったタブに、オレンジの「●」を表示（元の値に戻せば消える）。ページが受け持つ設定の部分（`GetSection`）を、保存したときと JSON で比べている
  - 「全般」の「自動保存する」をチェックすると、下に保存間隔などの詳細設定が出る（OFF の間は隠れた項目のエラーを数えない）
  - どこかのタブにエラーがあると、上部の「設定」ボタンにも同じ印を表示
  - 「!」と「●」は、タブ・上部ボタンの文字の右の余白に、上寄せで小さく出す（文字に重ならず、印が出ても幅が変わらない）
- 「エラー一覧」ペイン（下。VS の「エラー一覧」、VS Code の「問題」と同じ役割）
  - ほかの全ペインのエラーを表にする（内容 / ペイン / 場所）。行をクリック（Enter）すると、そのペインを開いて前に出し（設定ならそのタブを選ぶ）、エラーの入力欄にフォーカスを移す（文字の欄は全選択。スクロールの外なら見えるところまでスクロール）
  - 入力欄へ飛ぶ仕組み：`ErrorItem` にエラーを持つ ViewModel（`Owner`）とプロパティ名（`PropertyName`）を入れておく。`ErrorListViewModel` が `FocusFieldMessage` を送り、`MainWindow` が受けて `Controls/BoundFieldFocus` で「その ViewModel のそのプロパティにバインドしている部品」を全ウィンドウ（フローティングも）から探してフォーカスする。XAML に目印は要らない（Text / Value / IsChecked / SelectedItem など、どのバインドでも見つかる）。ペインを開いた直後は画面が出来上がるのを待ってから探す
  - 新しいエラーが出ると、このペインを表示してタブを前に出す（入力中のフォーカスは奪わない）。上の「新しいエラーが出たら開く」を OFF にすると勝手に開かない。起動直後は開かない
  - 種類はエラーと警告の2つ（`ErrorItem.Severity`：`IssueSeverity.Error` / `Warning`。省略時はエラー）。エラーが上に並ぶ。印はエラーが赤丸、警告が橙の三角（`Views/ErrorBadge` の `Severity`）。上に件数（エラー n 件 / 警告 n 件）
  - 自動で開くのは新しいエラーが出たときだけ（警告では開かない）。上部ボタンの赤い印もエラーだけ。警告は件数だけ「エラー一覧 (2・警告 1)」のように出る
  - エラーがあるあいだは、上部の「エラー一覧 (n)」ボタンに印と件数が出る
  - 仕組み：エラーは `SetError` で1か所（`ViewModels/ValidatingObject.cs`）に入れる。ペイン（`PaneViewModel`）と設定のページはこれを継承していて、入力欄の赤枠（`INotifyDataErrorInfo`）・`HasErrors`・`GetErrorItems()`（エラー一覧の中身）はどれもそこから作られる。`ErrorListViewModel` が各ペインの `HasErrors` の PropertyChanged を合図に一覧を作り直す（見張るペインは `MainViewModel` が `Watch(Panes)` で渡す。コンストラクタで全ペインを受け取ると、自分も PaneViewModel なので DI が循環するため）
  - 新しいペインにエラーを付けるときは、値が変わったところ（`OnXxxChanged` など）で `SetError` を呼ぶだけ。override も XAML も要らない。赤枠・エラー一覧（クリックでそのペインを開いて入力欄へ飛ぶ）・上部ボタンの印が自動で出る
    ```csharp
    partial void OnPortChanged(int value) =>
        SetError(nameof(Port), value is < 1 or > 65535 ? "Enter 1 to 65535." : null);   // null で消える

    SetError(nameof(Name), "Name is long.", label: "名前", severity: IssueSeverity.Warning);   // 場所の表示と警告
    ```
    - 1つのプロパティにつき1件（新しいメッセージで置き換わる）。エラーの値を設定に書きたくないときは `HasError(nameof(Port))` で確かめる
    - クリックしたときの動きを変えたいときだけ `GetErrorItems()` を override する（設定ペインは、ページのタブを選ぶために override している）
- 共通スタイル（`Styles/`）
  - `Colors/Slate.xaml` / `Dark.xaml` / `Light.xaml` / `Standard.xaml`: テーマごとの色（`Brush.Text` / `Brush.Window` / `Brush.Panel` / `Brush.Editor` / `Brush.GridSelection`（表で選んでいるセル） / `Brush.Border` / `Brush.Accent` / `Brush.Checked` など、OS の色（SystemColors）の上書き、グラフの色 `Plot.～`）
    - 画面側では色コードを直接書かずに `{DynamicResource Brush.～}` で参照する（StaticResource だとテーマを切り替えても色が変わらない）
  - `Typography.xaml`: フォント・文字サイズと、文字スタイル（Text.Title / Heading / Label / Body / Caption / Error / Code）
  - `Theme.xaml`: ボタン・入力欄・コンボボックス・チェックボックス・ラジオボタン・スクロールバー・DataGrid・タブ・メニューバー・右クリックメニューなどの暗黙スタイル（テンプレートごと置き換え）
    - DataGrid の編集できるセルにマウスを乗せると、右端に鉛筆の印が出る。編集できない列（`IsReadOnly="True"`）・表全体が読み取り専用の表・編集用テンプレートのないテンプレート列（チェックボックスやボタンを直接置いた列）には出ない
- テーマ（設定 →「外観」で選ぶ。その場で切り替わる）
  - スレート（青みのダーク。VS の「クール スレート」風。既定） / ダーク（VS のダーク） / ライト（VS のライト） / 標準（WPF のデフォルト）
  - 「標準」はコントロールの見た目（`Styles/Theme.xaml`）を読み込まず、WPF・AvalonDock のデフォルトの見た目にする（自前のタイトルバーはそのまま）。
    読み込むものが変わるので、「標準」とほかのテーマの間の切り替えは、設定を保存して再起動すると反映される
  - スタイルは App.xaml で既定（スレート）を読み込み、起動時に `AppearanceService.LoadStyles` が設定のテーマに合わせて入れ替える（XAML デザイナーがリソースを見つけられるよう、App.xaml の読み込みは残している）
  - 仕組みは Visual Studio と同じ：色に名前を付けて DynamicResource で参照し、テーマを変えたら色の辞書を差し替える（`Services/AppearanceService.ApplyTheme`）
  - AvalonDock は `MainWindow.xaml.cs` の `CreateDockTheme` でテーマごと入れ替える（AvalonDock の既存テーマから近いものを選ぶ。スレート・ダーク → `Vs2013DarkTheme`、ライト → `Vs2013LightTheme`、標準 → テーマなし）
  - グラフ（ScottPlot）は `GraphView.xaml.cs` が色の辞書の `Plot.～` を見ていて、テーマが変わると塗り直す
  - 選んだテーマは `appearance.json` に保存され、元に戻す/やり直しもできる
- enum を画面に出すときの名前
  - enum の値に `[Display(Name = "表示名")]` を付けると、その enum を出すところ（ComboBox など）では、どこでも表示名が出る（App.xaml の `System.Enum` 用の DataTemplate が全部の enum に効くので、enum を増やしても XAML は足さなくてよい）。ComboBox は `ItemsSource="{Binding 値の一覧}" SelectedItem="{Binding 値}"` だけでよい（値の一覧は `Enum.GetValues<列挙型>()`）。コードで表示名がほしいときは `値.GetDisplayName()`
  - 場所によって長さを変えたいときは、`[Display(Name = "Pulse Generator", ShortName = "PG")]` のように短い名前も付け、短くしたい所だけ `{Binding 値, Converter={StaticResource EnumDisplayName}, ConverterParameter=Short}`（コードでは `GetDisplayName(EnumTextKind.Short)`）。何も指定しない所は `Name` が出る
  - 名前の種類をもっと増やしたいときは、`[EnumText(EnumTextKind.Menu, "Pulse generator waveform")]` のように用途ごとの名前を付け、使う所で `ConverterParameter=Menu`（コードでは `GetDisplayName(EnumTextKind.Menu)`）。用途の名前は `Settings/EnumTextAttribute.cs` の `EnumTextKind` に足す。付けていない値は `Name` が出る（例：グラフペインの「追加 ▾」）
  - JSON には enum の名前で保存されるので、表示名を変えても前の設定はそのまま読める
  - 例：テーマ（`AppTheme`）、デバイス名（`DeviceKind`）
    - x:Key 付きのスタイルを作るときは `BasedOn="{StaticResource {x:Type TextBox}}"` のように暗黙スタイルを引き継ぐ（引き継がないと白い標準の見た目に戻る）
  - `Controls.xaml`: 入力欄・一覧のスタイル（Input.TextBox / Input.Code / Input.CheckBox / List.Plain / List.Code）
  - 使い方: `<TextBlock Style="{StaticResource Text.Heading}" />`
  - 文字サイズは DynamicResource なので、設定ペインの「文字サイズ」を変えるとアプリ全体に即反映
- 数値入力の部品（`Controls/NumericUpDown`）
  - テキストボックス＋上下ボタン。↑↓キーでも増減、押しっぱなしで連続増減
  - PageUp/PageDown とマウスホイール（フォーカス時）は `LargeIncrement`（未指定なら Increment の10倍）ずつ。Ctrl＋ホイールは Increment ずつの微調整。高精細ホイール・タッチパッドの細かい回転は 1ノッチ分（Delta 120）たまるごとに1刻み進む（1イベントごとに進めると進みすぎるため。NumericWheel も同じ）
  - `Minimum` / `Maximum` の外には出ない（端に達したボタンは無効）。`Increment` で増減幅、`DecimalPlaces` で小数の桁数
  - 使い方: `<controls:NumericUpDown Value="{Binding X}" Minimum="0" Maximum="10" Increment="0.1" DecimalPlaces="1" Style="{StaticResource Input.Numeric}" />`
- 設定の保存（`Settings/`, `Services/SettingsService.cs`）
  - 設定は**フォルダ**単位で保存する。中にセクションごとの JSON（`general.json`, `appearance.json`, `items.json`, `waveforms.json`, `device-settings.json`）を作る
    - どのセクションをどのファイルに入れるかは `JsonSettingsService.Sections` の一覧で決める（増やすときは1行足す）
    - 開くとき、フォルダにないファイルのセクションは初期値になる（後からセクションを増やしても古いフォルダを開ける）
  - 設定ペイン下の「保存」で今のフォルダに上書き保存。まだ保存先が決まっていない（初回）ときは保存先フォルダを聞く
  - 保存は一時ファイル（`xxx.json.tmp`）に書いてから本物と差し替える。途中で失敗しても元のファイルが空や書きかけにならない。直前の内容は `xxx.json.bak` として1つ残る
  - 読み込むとき、`xxx.json` がない・壊れている場合は `xxx.json.bak` を代わりに読み、そのことをダイアログで知らせる。起動時に設定を読めず初期値で始めた場合もダイアログで知らせる
  - 「開く...」でフォルダを選んで読み込み、「名前を付けて保存...」で保存先フォルダを選べる。最後に使ったフォルダは次回起動時に自動で開く
  - 既に設定ファイルがあるフォルダに保存するときは上書きを確認。設定ファイルが1つもないフォルダは開けない
  - フォルダ選択やメッセージは `IDialogService` 経由で出す（ViewModel から OpenFolderDialog / MessageBox を直接使わない）
    - メッセージ（お知らせ `ShowInfo`・エラー `ShowError`・警告 `ShowWarning` は OK だけ、確認 `Confirm` は OK/キャンセル、`AskYesNoCancel` は はい/いいえ/キャンセル）は自作の `Views/MessageDialog`：タイトルバーなし、色はテーマに合わせる。どこをつかんでもドラッグで動かせる。Enter で最初のボタン、Esc でキャンセル、Ctrl+C で文をコピー。`MessageDialog.Show(owner, message, caption, MessageBoxButton, MessageBoxImage)` で MessageBox と同じように使える
    - ファイル・フォルダの選択は Windows のダイアログのまま（見た目は変えられない）
  - 「↶ 元に戻す」(Ctrl+Z) / 「↷ やり直し」(Ctrl+Y) で1つずつ戻す・進める。同じ項目の続けての変更（文字入力など）は1回分にまとまる。戻れるのは最大 50 回（`JsonSettingsService.MaxHistory`。古いものから捨てる）
  - 「保存した状態に戻す」で最後に保存した状態にまとめて戻る（これも Undo で取り消せる）。「開く」で Undo の履歴は消える
  - 未保存の変更があるまま終了しようとすると、保存するか確認する
  - 保存する項目は `Settings/AppSettings.cs` に定義（画面と同じ形でなくてよい。例：自動保存の設定は入れ子のクラスでひとまとめ）
  - プロパティの型を abstract な基底クラスにしてよい（派生クラスの値まで保存される）。`Settings` の名前空間の abstract なクラスは、派生クラスが自動で登録され、JSON に `"$type": "クラス名"` が付く（`Settings/AutoDerivedTypes.cs`）
    - クラス名を変えると、前に保存したファイルが読めなくなる。変えるときは、基底クラスに `[JsonPolymorphic(TypeDiscriminatorPropertyName = "$type")]` と `[JsonDerivedType(typeof(新しい名前), "前の名前")]` を書いて目印を固定する
  - 画面との対応付けは各ページで手書き：設定 → 画面は `LoadFrom`、画面 → 設定は各プロパティの `OnXxxChanged` で `Write("General.UserName", s => ...)`
  - 設定の書き換えは全部 `ISettingsService.Edit(key, s => ..., this)` を通す（Undo の記録 → 書き換え → 「未保存」の更新 → `Changed` をまとめて行う。「元に戻す」「開く」で読み直している最中の書き戻しは無視する）
    - `key` は `AppSettings` の一番上から、変えたものまでの道順を `.` でつないで書く。ViewModel や画面の名前、動作の名前（追加・削除など）は入れない
      - プロパティは名前（`General.UserName`）。リストや辞書の1件は id・uuid・機種名（`Items.{Id}.Name`、`Waveforms.{デバイス名}.{uuid}.Name`）。id のないもの（パルス・セグメント・信号）は番号（`…Pulses.0.Segments.1.HoldTime`）
      - 変えたものが複数なら、全部が入る一番下の場所で止める（行の追加・削除は `Items.{Id}`、パルスの追加・削除は `….Pulses`、インポートは `Waveforms`）。迷ったら1段上
    - 同じ `key` の続けての変更（1.5 秒以内）は1回分の Undo にまとまる。追加・削除・インポートのように1回ずつ戻したい操作は `Edit(key, s => ..., this, merge: false)`
    - 何か所もの変更（貼り付けで何セルも書き換えるなど）を1回分の Undo にしたいときは、`using (_settings.BeginBatch()) { ... }` で囲む。中の `Edit` は全部で1回分になる（行のセッターの中で `Edit` を呼んでいてもよい）
  - ほかのペインが変えた値に合わせたいときは `Changed` を聞く。保存を待たず、`Edit` のたびに出る

    ```csharp
    settings.Changed += (_, e) =>
    {
        if (e.Source == this) return;          // 自分の変更は無視する
        if (e.Is("General.Device")) Reload();  // その項目、またはその下（General.Device.～）が変わったら
    };
    ```

    - 「元に戻す」「やり直し」「開く」「保存した状態に戻す」では `Changed` は出ない（`Reloaded` で全部読み直す）
    - `Changed` を受けて値を読み直している最中の `Edit` は無視される（読み直しが新しい変更として記録されない）
  - 項目を増やすときは `[ObservableProperty]`・`OnXxxChanged`・`LoadFrom` の3か所と、`AppSettings` 側に追加する。ページを増やすときは、受け持つ設定の部分を `GetSection` で返す（タブの「●」に使う）。入力のルールがあれば `OnXxxChanged` で `SetError` を呼ぶ（初期値のままだと `OnXxxChanged` が呼ばれないので、コンストラクタの `Load()` のあとでも1回確かめる）
- 「一覧」ペイン（`ItemListViewModel` / `Views/ItemListView.xaml`）
  - 「追加 ▾」（DropDownButton）で種類を選ぶと、表（DataGrid）に1行追加
  - 列：名前・種類・備考・有効（チェックボックス）・状態・削除ボタン
    - 状態：「新」= 追加してまだ保存していない / 「●」= 保存したあとに編集した（元の値に戻せば消える）
  - 上に「◯件（未保存：新規 ◯ / 編集 ◯ / 削除 ◯）」を表示。無効にした行は文字が薄くなる
  - Excel と同じく、セル単位で選んでコピー・貼り付けできる（`Controls/DataGridClipboard`）
    - Ctrl+C：選んだセルをタブ区切りでコピー / Ctrl+V：1つの値なら選んだ全部のセルに入れる。複数の値なら、選んだ範囲の左上から同じ形で入れる（コピーした行数より多くの行を選んでいれば、選んだ行それぞれにくり返して入れる）/ Ctrl+D：列ごとに一番上の値を下のセルに入れる
    - 編集できない列（種類・状態）は飛ばす。「有効」は true/false（1/0）で入る。貼り付け・下へコピー1回が、元に戻す1回分
    - 詳細パネルに出るのは、今のセルの行
  - 表の上の Filter で絞り込める。Clear か Esc で外す
    - Filter にただの文字を書くと、名前か備考にその文字を含む行（大文字小文字は区別しない）
    - Filter に式を書くと、式に合う行（`==` `!=` `<` `>` `&&` `||` や `.Contains(` を含むと式として読む。NuGet の System.Linq.Dynamic.Core、Apache-2.0）
      - 例：`Name == "CO" && Enabled == true` / `Notes.Contains("x")` / `Category == "センサ" || TypeName == "MQTT"`
      - 文字は `"` で囲む。使える名前は行の ViewModel（`ItemRowViewModel`）のプロパティ：`Name`・`Notes`・`Enabled`・`TypeName`・`Category`・`Status`・`IsNew`・`IsModified`
      - 式が読めないときは、欄の右に理由が赤で出る（その間は絞り込まない）
      - 式で使える名前を増やすときは、`ItemRowViewModel` にプロパティを足す
    - 「Presets ▾」：保存したプリセットを選ぶと、その文字が Filter に入る。「Save Current Filter...」で今の文字に名前を付けて保存（同じ名前は確かめてから上書き）、「Delete」で消す
      - プリセットは設定フォルダの `item-filters.json` に保存される（`AppSettings.ItemFilters`）。保存・元に戻すが効く
    - 絞り込むのは画面に出す行だけ。保存・元に戻すは全行が相手のまま。貼り付け・下へコピーは見えている行にだけ入る
    - 絞り込み中は右に「Showing ◯ of ◯」を出す。絞り込みに合わない行を追加すると、絞り込みを外してから足す
    - 名前・備考を編集して絞り込みに合わなくなっても、その行はすぐには消えない（絞り込みを変えたときに消える）
  - 表を右クリックすると、メニューが出る（`Controls/DataGridCommands`）
    - Reset Sort：見出しのクリックで並べ替えたのを、元の順に戻す
    - ほかの表に付けるとき：`<MenuItem Header="Reset Sort" Command="controls:DataGridCommands.ResetSort" CommandTarget="{Binding PlacementTarget, RelativeSource={RelativeSource AncestorType=ContextMenu}}" />` のように書く
    - ほかの表に付けるとき：`DataGrid` に `controls:DataGridClipboard.IsEnabled="True"`・`SelectionUnit="Cell"`・`SelectionMode="Extended"` を付け、表の ViewModel に `IGridCellEditor`（文字を受け取って書き換える）を実装する。書き換える列の名前は列の `SortMemberPath`（テンプレート列は自分で書く）。`SetCellTexts` は `BeginBatch` で囲むと、貼り付け1回が元に戻す1回分になる
  - 行（詳細設定を含む）は設定の一部として、設定フォルダの `items.json` に保存され、次回起動時に復元される
    - 保存データは `Settings/ItemSettings.cs`（`ItemData` と、分類ごとの詳細 `SensorData` など）
    - 詳細設定は型が分類ごとに違うので、JSON に `"kind": "sensor"` のような目印を付けて保存（`[JsonPolymorphic]` / `[JsonDerivedType]`）
    - 追加・削除・編集のたびに全行を設定に書き写すので、設定ペインの「保存」「保存した状態に戻す」、終了時の確認がそのまま効く
    - 「↶」「↷」(Ctrl+Z / Ctrl+Y) で元に戻す・やり直し（設定ペインと同じ履歴）
  - 表の右に、選んだ行の詳細パネル（間のつまみで幅を変更可）。名前・備考・有効と、種類の分類ごとの詳細設定を編集できる
    - 詳細設定は分類ごとにクラスが違う（`ViewModels/ItemDetailsViewModels.cs`：センサ / アクチュエータ / 通信 / その他）
    - 表示は型ごとの DataTemplate（`ItemListView.xaml` の Resources）で自動で切り替わる
    - 詳細設定を変えた場合も、その行の「状態」に ● が付く
    - 項目を増やすときは `[ObservableProperty]`・`ToData`・`Load` と、`ItemSettings.cs` の record に追加する
- 「グラフ」ペイン（`GraphViewModel` / `Views/GraphView.xaml`、ScottPlot.WPF 5.x）
  - 波形は設定の一部（`AppSettings.Waveforms` → 設定フォルダの `waveforms.json`）。保存・開く・元に戻すがそのまま効く
    - 形：`"waveforms"` → デバイス名 → uuid → `pulseCollection` → `segmentCollection`（`Settings/WaveformSettings.cs`）
    - uuid は GUID の形（`3f2a9c1e-5b7d-4e8a-9f01-2c3d4e5f6a7b`）で、アプリの中では `Guid` で持つ。GUID の形でないキーがあると、そのファイルは読み込みエラーになる（設定なら `.bak` を読むか、ダイアログで知らせる）
    - どの機種の中身にも表示名 `name`（`DeviceData.Name`）があり、グラフペインの一覧には「デバイス名 / 表示名」で出る（空なら uuid）
    - 「追加 ▾」で新しく作るときの初期の中身は、各データクラスの `CreateNew()`（`WaveformData` はパルス1つ・セグメント1つ、`DcSourceData` は信号1つ）。`DeviceTypes.Create` がデバイス名から選ぶ。読み込みでは使われない
    - デバイス名は enum の `DeviceKind`（`Settings/WaveformSettings.cs`）。JSON のキーには enum の名前（`PulseGen`）が書かれる。ファイルに知らない名前があると、読み込みはエラーになる。画面には `[Display]` の名前が出る（「追加 ▾」は用途ごとの名前 `[EnumText(EnumTextKind.Menu)]`、波形の一覧は短い `ShortName`）
    - 中身の型はデバイス名で決まる（`DeviceTypes` の表。`DeviceKind` にあって表にまだない機種は `UnknownDeviceData` として中身をそのまま保持）
    - 「キーの enum → Id → 中身（型はキーで決まる）」の表の JSON は、`Settings/KeyedTypeTableConverter.cs` で読み書きする。同じ形の表を増やすときは、これを継承して `TypeFor`（キー → 中身の型）と `Create` だけ書く（例：`DeviceTableConverter`）
    - デバイス名ごとに型を選んで読み書きするのは `DeviceTableConverter`
    - クラスに書いていない項目も `[JsonExtensionData]` で保持し、保存時にそのまま書き戻す
    - 既存のファイルは、設定フォルダに `waveforms.json` という名前で置けば読み込める
  - デバイス / uuid を選ぶと、その中身を1つのグラフに描く（パルスを持つ機種なら、パルスを順番につなげた1本の波形になる）
    - データ → 線（`Series`）の変換は機種ごとのクラス（`Graphs/SeriesConverters.cs`、DI に `ISeriesConverter` として登録）
    - 機種を増やすときは：`DeviceKind` の値（と `[Display]`）・`DeviceData` の派生クラス・`DeviceTypes` の表・変換クラスと DI の登録。グラフ側は変えなくてよい
    - ViewModel は描く線だけを持ち、描くのは View のコードビハインド
  - 上のバーの「↶」「↷」と Ctrl+Z / Ctrl+Y で元に戻す・やり直し（設定全体の1つの履歴。入力欄の中でも文字単位ではなくデータの Undo になる）
  - 上の「追加 ▾」で機種を選ぶと、その機種の波形（新しい uuid）を1つ追加。「削除」で選んでいる波形を削除。「名前」で表示名を変更（ほかの波形と同じ名前はエラー：赤枠とメッセージが出て、設定には書かない。新しい波形の名前も重ならないように付ける）
  - 時間 0・電圧 0 に線を引く。下の表でセグメントを選ぶと、グラフのその部分を太いオレンジの線で目立たせる（どこかは機種ごとの定義の `GetHighlight` が決める）
  - 波形は点同士を線でつなぎ、点を表示（青い丸＝動かせる点、灰色の四角＝動かせない点（始まりの点など））。各点から横軸・縦軸へ点線の補助線を引く
  - グラフ上の丸（動かせる点）をマウスでつまんで動かせる。どの点を・どの方向に・どの刻みで動かせるかは機種ごとの定義（`Graphs/SeriesConverters.cs` の `GetHandles` / `Move`）が決める
    - セグメントは「目標電圧 `targetVoltage`（V）・到達時間 `rampTime`（ns。前の電圧から目標電圧まで直線で変わる時間）・保持時間 `holdTime`（ns。目標電圧を保つ時間）」の3つで持ち、この3つで保存する
      - 前の形式（`slewRate` と、到達時間＋保持時間の `duration`）のファイルも読める。読み込んだときに 到達時間＝電圧の差÷スルーレート、保持時間＝duration−到達時間 に直し（`WaveformData.OnDeserialized`）、次の保存からは今の形式で書く
    - 設定できる値の範囲と刻み・新しく作るときの初期値は機種（デバイス名）ごと（`Settings/DeviceLimits.cs`）
      - リミットのクラスはデータの形（パラメータの種類）ごと：パルスを持つ機種は `PulseLimits`、DC は `DcLimits`（親は `DeviceLimits`）。パラメータの種類が違う機種を増やすときは、データクラス・リミットのクラス・変換クラス・編集欄を1組ずつ作る
      - 機種ごとの値は `DeviceTypes` の表（`Settings/WaveformSettings.cs`）に `new PulseLimits { VoltageStep = ..., ... }` のように書く（書かなかった項目はクラスに書いてある初期値）。同じデータの形の機種は、表に1行足すだけで別の範囲にできる
      - 使う側は `DeviceTypes.LimitsFor(機種名)` で引き、自分の型にキャストして使う（グラフペインは選んでいる機種のものを `GraphViewModel.Limits` で持ち、変換の `GetHandles` / `Normalize`（`SeriesConverter<データの型, リミットの型>`）と編集欄に渡す）
      - `PulseLimits`：セグメントの3つの値それぞれにかかる
        - 目標電圧（と初期電圧）：最小〜最大、1.43617V 刻み（最小・最大は仮の値 ±14.3617V）。刻みは最小から数える（最小＋n×1.43617V）。最大が刻みに乗っていなければ、最大を超えない一番上の刻みまで
        - 到達時間：`RampTimeMinNs`〜`RampTimeMaxNs`、`TimeStepNs` 刻み（ns の整数で書く。仮の値 50ns〜1,000,000ns、50ns 刻み）
        - 保持時間：`HoldTimeMinNs`〜`HoldTimeMaxNs`、`TimeStepNs` 刻み（仮の値 50ns〜1,000,000ns、50ns 刻み）
      - `DcLimits`：信号の時間：`DurationMinNs`〜`DurationMaxNs`、`DurationStepNs` 刻み（仮の値 50ns〜1,000,000ns、50ns 刻み）
      - 新しく作るときの初期値（`PulseLimits`：初期電圧 0V、目標電圧 5V、到達時間 1,000ns、保持時間 10,000ns。`DcLimits`：信号 10,000ns）も `Default～` に数字で書く（機種ごとに変えられる）。刻みに乗っていなくてもよく、各データクラスの `CreateNew(limits)` が刻みのいちばん近い値に丸めて範囲に収めてから使う（目標電圧 5V → 4.30851V。範囲や刻みを変えても初期値が範囲外にならない）
      - 表に入力した値・グラフで動かした値は、書き込むたびに機種ごとの `Normalize` で刻みに丸めて範囲に収める（直した値が表に出る）。範囲外の値が入った既存のファイルは、読み込んだだけでは直さず、その波形を編集したときにまとめて直す
    - 時間の最小が刻み以上なので、グラフの点は重ならない。点はどれも横＝時間の刻み、縦＝電圧の刻みの上に乗る
    - パルスを持つ機種：最初の (0, 0) 以外の全部の点（到達の点・終わりの点）。横は時間の刻み、縦は電圧の刻みで動く。動くのはその点だけ（到達の点を横に動かすとそのセグメントの到達時間と保持時間、終わりの点を横に動かすとそのセグメントの保持時間と次のセグメントの到達時間を計算し直す。どれも範囲に収まるところまでしか動かない）
    - DC：今はドラッグなし（角の点は灰色の四角で印だけ）
    - DC の編集欄は信号の表（レベルの選択・時間 (µs)・各行の ↑追加 / ↓追加 / 削除。最後の1つは消せない）。行を選ぶと、グラフのその信号をオレンジで目立たせる。信号の時間は `DcLimits` の範囲と刻み
    - ドラッグ中は丸だけ動き、離したときに1回だけ書き込む（Undo はドラッグ1回で1回分。表示範囲もそのまま）
  - DC の機種は `signals`（`level` が "Hi" / "Low" / "Zero" の文字と `duration`（ns））を順に並べた矩形波で描く（Hi = 2V、Low = −2V、Zero = 0V。`DcLevel.ToVoltage`）
  - グラフの右上の「＋」「－」で拡大・縮小、「全体」で全体表示（マウスのホイール・ドラッグでも操作できる）
  - 「エクスポート...」で選んでいる波形1つを別の JSON ファイルに書き出し、「インポート...」で JSON ファイルの波形を追加する
    - ファイルの形は waveforms.json の `"waveforms"` の中身と同じ（`{ "デバイス名": { "uuid": { ... } } }`、中身が1つだけ）。デバイス名も入るので、読み込むときに型が決まる。waveforms.json そのものもインポートできる
    - インポートで同じ機種に同じ uuid があれば、新しい uuid を付けて別のものとして足す。インポートも元に戻すで取り消せる
  - 下の編集欄で中身を編集。機種ごとに ViewModel（`ViewModels/WaveformEditors/`）と View（`Views/WaveformEditors/` の UserControl）が1組ずつあり、`GraphView.xaml` の DataTemplate で結び付ける
    - 機種を増やすとき：データクラスと `DeviceTypes` の表 → グラフの定義（`SeriesConverter<T>`）と DI → 編集欄の ViewModel と `GraphViewModel.RebuildEditor` の1行 → 編集欄の UserControl と DataTemplate の1つ
    - 単位：時間（rampTime / holdTime / DC の duration）はファイルもアプリの中も ns の整数（`long`）。リミットの時間も ns の整数で書く（`～Ns`）。グラフと表だけ µs で見せる（換算は `TimeUnit`。µs → ns はいちばん近い整数に丸める。リミットの `～Us` は画面用に ns から計算した値）。前のファイルに小数で書かれた時間（10000.0 など）も読める（`NsJsonConverter`。いちばん近い整数にする）
    - パルスを持つ機種：上に「初期電圧 (V)」（時間 0 での電圧。ファイルの `restingVoltage`。変えるとグラフの始まりの点が動く）、左にパルスの一覧（先頭に追加・最後に追加・コピー・削除。コピーはすぐ下に複製）。パルスもセグメントも必ず1つ以上（最後の1つは削除ボタンが押せない。新しいパルス・新しい波形はセグメントを1つ持った状態で作る）。パルスの名前は並び順で Pulse0, Pulse1, ... と自動で付き、追加・コピー・削除のたびに振り直す（画面からは変えられない）、右に選んだパルスの名前とセグメントの表（各行の「↑追加」「↓追加」でその行の前・後ろに追加、「＋ 最後に追加」、削除、値の編集）。数値のセルは編集中にマウスホイールで増減（`Controls/NumericWheel`。電圧・到達時間・保持時間はホイールで1刻み（最小単位）、Shift か Ctrl を押しながらで10刻み。範囲の外には行かない）。上の「初期電圧」の右に、設定できる範囲と刻みを表示
    - 電圧源：電圧と電流制限
    - 編集欄は値を自分で持たず、get / set で毎回 `Current` を読み書きする（`GraphViewModel.Data<T>()` / `Write<T>()`）
    - 追加・削除・編集はどれも元に戻すで取り消せる。グラフも編集のたびに描き直す
    - 選んだものはデータそのものではなく場所（デバイス名・uuid）で覚え、使うたびに `Current` から探し直す
    - セグメント → 点 の変換（`WaveformSeriesConverter.Layout`）：restingVoltage から始め、各セグメントは到達時間かけて目標電圧まで直線で変わり、保持時間の間保つ。次のパルスは前のパルスの終わりの時刻・電圧から続ける
- 名前の入力欄（`Styles/Controls.xaml` の `Input.Name`）
  - `<TextBox Text="{Binding Name, UpdateSourceTrigger=PropertyChanged}" Style="{StaticResource Input.Name}" />` で、文字数の上限（それ以上は打てない）と幅がそろう。例：設定の「ユーザー名」、グラフペインの「名前」
  - 上限は `Settings/InputLimits.cs` の定数（`NameLength`）。ViewModel の確かめでも同じ定数を使う。XAML で直接使うなら `MaxLength="{x:Static settings:InputLimits.NameLength}"`
  - 入力欄の幅は用途ごとのリソース `Width.Name` / `Width.Url` / `Width.Number`（`Width="{StaticResource Width.Url}"`）
- 押すと一覧が開くボタンの部品（`Controls/DropDownButton`）
  - 一覧は `MaxDropDownHeight`（既定 250）を超えるとスクロール。検索欄は既定では出さない。`IsSearchEnabled="True"` で出して絞り込める（例：「定型文 ▾」、一覧ペインの「追加 ▾」）
  - 検索は `DisplayMemberPath` の文字（なければ `ToString()`、enum なら定義の名前）で行う。`ItemTemplate` で見た目を変えたときは、同じコンバータを `SearchTextConverter`（と `SearchTextConverterParameter`）に渡すと、見えている文字で検索できる（例：`SearchTextConverter="{StaticResource EnumDisplayName}" SearchTextConverterParameter="Menu"`）
  - ↑↓で移動・Enter で決定・Esc で閉じる。選んだ項目は `Command` の引数として渡される
  - 一覧を出す方向は `DropDownPlacement="Bottom|Top|Right|Left"`（既定は下）。画面に入りきらなければ自動で反対側に出る
  - 使い方: `<controls:DropDownButton Header="定型文" ItemsSource="{Binding Snippets}" DisplayMemberPath="Name" Command="{Binding InsertSnippetCommand}" Style="{StaticResource Input.DropDown}" />`
  - 例：ドキュメントの「定型文 ▾」で、選んだ定型文を末尾に追加する
- 配置を記憶
  - 隠して再表示すると、隠す前の位置に戻る
  - 終了時に `%LocalAppData%\DockSample\layout.xml` へ保存し、次回起動時に復元（ファイルを消すと初期配置に戻る）
- 各ペインの中身は `Views/` の UserControl に分割。`App.xaml` で ViewModel → View を対応付け

## 構成

```
DockSample/
├─ App.xaml(.cs)            DI 設定 / ViewModel→View の DataTemplate
├─ MainWindow.xaml(.cs)     ボタン + DockingManager / レイアウト保存・復元の呼び出し
├─ Views/                   各ペインの UserControl
├─ Controls/                使い回す部品（NumericUpDown / DropDownButton / NumericWheel / DataGridColumnLines）
├─ ViewModels/              Main / Pane(基底) / Document / Explorer, Properties, Output
├─ Settings/                保存する設定のクラス
├─ Graphs/                  機種のデータ → グラフの線 の変換
├─ Docking/                 LayoutInitializer(初期配置) / DockLayoutStore(保存・復元)
├─ Styles/                  文字・コントロールの共通スタイル
├─ Converters/              bool → Visibility(Hidden)
└─ Services/                ILogService(NLog) / IAppearanceService(文字サイズの変更) / ISettingsService(設定の保存) / IDialogService(フォルダ選択・メッセージ・文字の入力)

Contracts/                  アプリとサーバーでやりとりするデータの形（net9.0。両方から参照）
Server/                     サーバー（ASP.NET Core。REST・SignalR・Swagger UI）
DockSample.sln              全部入り（Windows の Visual Studio で開く）
Server.slnf                 Contracts と Server だけ（Windows 以外でもビルドできる）
```

## 実行

```
cd DockSample
dotnet run
```

Windows + .NET 9 SDK が必要（Dirkster.AvalonDock v5 を使用。v5 は net9 / net10 / net48 のみ対応）。

## サーバー（雛形）

アプリがつなぐサーバー。今は接続・切断と、進捗のログを流すところだけ（基盤につなぐ処理の代わりに、待ちながらログを流す）。

- 一度につなげるアプリは1台。ほかのアプリが接続中なら、接続は 409 で断る
- 接続のときに通信の決まりの版（`Contracts/Protocol.cs` の `Protocol.Version`）を比べ、違えば 400 で断る
- 接続の申し込みに SignalR の `ConnectionId` を入れておくと、アプリが切断せずに終わっても（落ちた・ネットワークが切れた）、SignalR が切れたところでサーバーが接続を解放する

| 種類 | 場所 | 内容 |
|---|---|---|
| REST | `POST /api/connect` | 接続（`ConnectRequest` → `ConnectResponse`）。終わるまでの間、進捗が SignalR に流れる |
| REST | `POST /api/disconnect` | 切断（`DisconnectRequest`） |
| SignalR | `/hubs/progress` | 進捗のログ（`IProgressClient.ReceiveProgress(ProgressLog)`） |
| 画面 | `/swagger` | Swagger UI。REST の API をブラウザで試せる（SignalR は試せない） |
| 説明書 | `/openapi/v1.json` | OpenAPI の説明書 |

試し方：

```
cd Server
dotnet run              # http://localhost:5080/swagger がブラウザで開く
```

サーバーを動かしたまま DockSample を起動し、上部の右端の「Disconnected」をクリックすると、接続して出力ペインに進捗のログが流れる。

Swagger UI の「Try it out」では、接続の例に今の版（`protocolVersion`）が最初から入っているので、そのまま「Execute」できる（`ConnectRequest` の `[DefaultValue]`）。

Windows サービスとして入れる：

- `DockSample.Server.exe --install-service`（管理者で実行）：サービス「DockSample Server」を登録して開始する（自動起動・落ちたら 5 秒後に再起動・`NT AUTHORITY\LocalService` で動く）。ファイアウォールで待ち受けるポートの受信を許可し、イベントログの出し元も登録する
- `DockSample.Server.exe --uninstall-service`：サービスを止めて消す。ファイアウォールの設定・イベントログの出し元も消す
- 待ち受ける URL は `Server/appsettings.json` の `Urls`（`http://0.0.0.0:5080`。LAN のほかの PC からもつなげる）。Visual Studio で起動したときは `launchSettings.json` の `http://localhost:5080`
- サービスのときのログは、イベントビューアーの「Windows ログ」→「Application」（ソース「DockSample Server」）。コンソールや Visual Studio で動かすときは、イベントログには出さない（出し元は `--install-service` で登録するので、登録していない PC でもエラーにならないように）
- Visual Studio やコンソールで起動したときは、普通のコンソールアプリとして動く（デバッグはそのままできる）
- 待ち受けるポートが使えない（ほかのプログラムが使っている・Windows が予約している）ときは、直し方を書いたメッセージをログ（サービスならイベントログ）に出して、失敗（終了コード 1）で終わる。サービスなら 5 秒後に再起動を3回まで試す。サービスを入れた PC で F5 のデバッグをするときは、先にサービスを止める（`sc stop DockSampleServer`）

インストーラ（Visual Studio Installer Projects。MSI を作る）：

1. Visual Studio の「拡張機能」→「拡張機能の管理」で「Microsoft Visual Studio Installer Projects 2022」を入れる
2. 発行の設定は、Server と DockSample の `Properties/PublishProfiles/Installer.pubxml` に用意してある（Release・win-x64・自己完結。入れる PC に .NET を入れなくてよい）。コマンドで試すなら `dotnet publish Server -p:PublishProfile=Installer`
3. ソリューションに「Setup Project」を追加する（サーバー用とクライアント用で1つずつ）
4. セットアップのプロジェクトのプロパティ：`InstallAllUsers` を `True`（全ユーザーに入れる）、`RemovePreviousVersions` を `True`（上書きで入れ直せる）。版を上げるときは `Version` を上げ、`ProductCode` を変えるか聞かれたら「はい」
5. 「ファイル システム」の「Application Folder」に、「追加」→「発行項目」で、プロジェクトと発行の設定「Installer」を選んで入れる。クライアントは「User's Programs Menu」にショートカットを置く
6. サーバー用だけ：「カスタム動作」の「Install」に、Application Folder の `DockSample.Server.exe` を追加して `Arguments` を `--install-service`、「Uninstall」にも追加して `--uninstall-service` にする（どちらも `InstallerClass` は `False`）
7. バージョン入りの名前にするなら、セットアップのプロジェクトのプロパティの `PostBuildEvent` に `powershell -NoProfile -ExecutionPolicy Bypass -File "$(ProjectDir)..\installer\Rename-Msi.ps1" "$(BuiltOuputPath)"` と書く（`$(ProjectDir)..` はセットアップのプロジェクトの場所に合わせる）。ビルドのあと、`ServerSetup-1.0.0.msi` のような名前のコピーもできる
8. Release でビルドすると、セットアップのプロジェクトの出力フォルダに `.msi` ができる

バージョンを上げるとき：

- アプリ（exe）のバージョンは、リポジトリの一番上の `Directory.Build.props` の `Version`（DockSample・Server・Contracts にまとめて効く）
  - 上げ方はセマンティック バージョニング（互換のない変更で 1 つ目、機能の追加で 2 つ目、直しで 3 つ目）
  - exe のプロパティの「ファイル バージョン」は `Version` に通し番号を付けたもの（`dotnet build -p:BuildNumber=123` で `1.0.0.123`。渡さなければ 0）。「製品バージョン」は、.NET SDK が自動で git のコミットの印を付ける（`1.0.0+3f2a9c1e…`）
  - ビルドした日時は、アセンブリの付属情報 `BuildDate`（`AssemblyMetadata`）に入る
  - 上部の右の「About」で、バージョン・コミット・ビルドした日時（PC の時刻）が出る（`Services/AppInfo.cs`）
- インストーラのバージョンは、セットアップのプロジェクトの `Version`（`Directory.Build.props` からは読めないので、同じ値に直す。`ProductCode` を変えるか聞かれたら「はい」）

API を増やすとき：

1. やりとりの形（`record`）と URL を `Contracts/` に足す（`ApiRoutes` に URL を書く）
2. `Server/` に `app.MapPost(...)` などで処理を書く。`WithSummary`・`Produces` を付けると、Swagger UI に説明と答えの形が出る
3. 互換性のない形に変えたら、`Protocol.Version` を 1 増やす

## コード規約

- `wpf-avalondock-sample/.editorconfig` にまとめてある（dotnet/runtime の `.editorconfig` をもとに、`var` を使う・`static readonly` は PascalCase など、このプロジェクトの書き方に合わせたもの）
- 名前：private / internal のフィールドは `_camelCase`、`static readonly` と定数のフィールドは PascalCase、インターフェースは `I` で始める、型・メソッド・プロパティは PascalCase、ローカル変数・引数は camelCase。違反すると警告（IDE1006）
- `DockSample.csproj` の `EnforceCodeStyleInBuild` で、ビルドでも警告になる
- `[ObservableProperty]` は partial プロパティに付ける（`[ObservableProperty] public partial string Name { get; set; }`）。フィールドに付けると警告（MVVMTK0042）。`Ctrl+.` で変換できる。.NET 9 で使うため `LangVersion` を `preview` にしてある
- 書き方の違反は「コードのクリーンアップ」（Ctrl+K, Ctrl+E）か `dotnet format` で直せる。名前の違反は自動では直らないので、`Ctrl+.` →「名前の違反を修正」で直す
