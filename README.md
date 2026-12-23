# config-craft

`key=value,` 形式の設定ファイルの作成を補助する Windows デスクトップアプリです。

## 開発環境

- Visual Studio 2013
- C# 5.0 / Windows Forms
- .NET Framework 4.5.1

`ConfigCraft.sln` を開いてビルドします。テストは「テスト エクスプローラー」から実行できます（MSTest）。

## 構成

| パス | 内容 |
| --- | --- |
| `src/ConfigCraft` | アプリ本体 |
| `src/ConfigCraft/Config` | 設定ファイルの読み書き処理 |
| `src/ConfigCraft/Definitions` | 設定定義ファイルの読み込みと値の検査 |
| `src/ConfigCraft/Controls` | 項目の種類に応じた入力用 Control |
| `tests/ConfigCraft.Tests` | 単体テスト |

## 設定ファイルの形式

```
# コメント
host=localhost,
port=8080,
name=test,
```

- 1行に1項目を `key=value,` の形で書きます。最後の項目も含め、末尾のカンマは必須です。
- `#` で始まる行はコメントです。行の途中の `#` はコメントではなく値の一部として扱います。
- 最初の `=` までがキー、行末のカンマの手前までが値です。値には `=` や `,` を含められます。
- キーと値の前後の空白は無視します。値は空でも構いません。
- 空行とコメントは、読み込んで保存しても維持されます。
- 文字コードは UTF-8 です。BOM なしで保存し、読み込みは BOM の有無を問いません。UTF-8 でないファイルはエラーになります。
- 形式に合わない行があると、行番号付きのエラーになります。

## 設定定義ファイルの形式

設定ファイルの各項目の種類を、JSON で指定します。0 か 1 の項目と数字の項目も、値ではなく `type` で区別します。

```json
{
  "settings": [
    { "key": "debug", "type": "flag" },
    { "key": "port", "type": "number", "min": 1, "max": 65535 },
    { "key": "rate", "type": "number", "step": 0.1, "decimalPlaces": 1 },
    { "key": "host", "type": "text", "maxLength": 100 },
    { "key": "mode", "type": "choice", "options": ["fast", "safe"] }
  ]
}
```

| `type` | 値 | Control | 指定できる項目 |
| --- | --- | --- | --- |
| `flag` | 0 か 1 | CheckBox | なし |
| `number` | 数字 | NumericUpDown | `min`、`max`（省略時は制限なし）、`step`（刻み幅。省略時は 1）、`decimalPlaces`（小数桁数。省略時は 0 で整数のみ） |
| `text` | 文字 | TextBox | `maxLength`（最大文字数。省略時は制限なし） |
| `choice` | 選択肢のどれか | ComboBox | `options`（選択肢。必須） |

- `key` と `type` は必須です。キーの重複や、表にない項目の指定はエラーになります。
- 数値に指数表記（`1e3` など）は使えません。
- 文字コードは UTF-8 です。BOM の有無は問いません。
- 設定ファイルの値が定義に合わない場合（範囲外、選択肢にないなど）も、値は変えずに保持し、合わない理由を取得できます。

## 開発方針

- ロジックを先に作成し、GUI は後から作成します。それまで `MainForm` は空の画面のままにします。
- ロジックは GUI に依存させず、単体テストで確認できるようにします。
- アプリの細かな設定はコードに埋め込まず、外部ファイルから読み込みます（項目の種類は上記の設定定義ファイル。それ以外の形式は未定）。
