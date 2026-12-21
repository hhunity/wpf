# CLAUDE.md

Claude への指示書。セッションの開始時に毎回読み込まれる。

## このリポジトリ

- `DockSample/`：WPF + Dirkster.AvalonDock のサンプル。MVVM は CommunityToolkit.Mvvm、DI は Microsoft.Extensions.DependencyInjection、ログは NLog、グラフは ScottPlot
- 機能・仕組みの説明は `README.md` にまとまっている。作業の前に関係する節を読む
- 対象は `net9.0-windows`（AvalonDock v5 の都合で net8 は不可）

## ビルド・確認

- WPF なので Windows でしかビルド・実行できない。この Mac には dotnet もない
  - コードを変えたら「ビルド・動作は未確認」と正直に伝える。確認してほしい手順（どこを操作すると何が起きるはずか）を添える
- Windows でのビルド：`dotnet build DockSample`
- `.editorconfig` の規約はビルドで警告になる（`EnforceCodeStyleInBuild`）。警告を増やさない書き方をする

## コードの書き方

- `.editorconfig` に従う。特に：
  - `namespace X;`（file-scoped）、using は namespace の外、使わない using は消す
  - `var` を使う、`this.` は付けない、`{` は次の行
  - private フィールドは `_camelCase`、const と static readonly は PascalCase、インターフェースは `I` 始まり
  - `[ObservableProperty]` は partial プロパティに付ける（`public partial string Name { get; set; }`）
- 色は直接書かず `{DynamicResource Brush.～}` で参照する（テーマ切り替えのため）
- x:Key 付きスタイルは `BasedOn="{StaticResource {x:Type ...}}"` で暗黙スタイルを引き継ぐ
- ViewModel から MessageBox / OpenFolderDialog を直接使わず `IDialogService` を通す
- 設定の書き換えは `ISettingsService.Edit(key, s => ...)` を通す
- コメントは日本語。何をしているかより「なぜそうしているか」を書く
- 画面に出す文言（ボタン・見出し・メッセージなど）は英語にする。既存の日本語の文言は書き換えない（英語と日本語が混ざってよい）

## README

- 以下のものを簡潔に書く
  - 画面で何ができるか
  - 部品の使い方（XAML の例）
  - ペインや設定項目を増やすときの手順
- 機能や使い方を変えたら、同じコミットで README の該当箇所も直す
- 実装の細部（なぜそう作ったか）は README ではなくコードのコメントに書く

## git

- コミットメッセージは英語。1 行目は命令形の短い要約（例：`Error list: add warning severity`）、空行のあと本文で何をなぜ変えたか
- コミット・プッシュは頼まれたときだけ

## やりとり

- 返答は日本語で、簡潔に
