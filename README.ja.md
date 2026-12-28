[English](README.md) · [Deutsch](README.de.md) · [Français](README.fr.md) · [Español](README.es.md) · **日本語** · [한국어](README.ko.md)

<p align="center"><img src="docs/SaberDeck-social-preview.png" width="640" alt="SaberDeck – Control OBS Studio from inside Beat Saber"></p>
<p align="center"><img src="docs/SaberDeck-icon.png" width="96" alt="SaberDeck icon"></p>
<p align="center"><sub>アイコン: zhHighwayRacer03 が <a href="https://www.canva.com">Canva</a> で作成。</sub></p>

# SaberDeck

[![release](https://img.shields.io/github/v/release/zhHighwayRacer03/SaberDeck?label=release&color=orange)](https://github.com/zhHighwayRacer03/SaberDeck/releases/latest) [![downloads](https://img.shields.io/github/downloads/zhHighwayRacer03/SaberDeck/total?label=downloads)](https://github.com/zhHighwayRacer03/SaberDeck/releases) [![License](https://img.shields.io/badge/License-SaberDeck%20License-green)](LICENSE) [![Beat Saber](https://img.shields.io/badge/Beat%20Saber-1.40.x%20%7C%201.42.x-blue)](#)

**VR コントローラーで Beat Saber の中から OBS Studio を操作** – シーン、音声、ソース、配信と録画、クイックアクション、
プライバシーモードを、ヘッドセットを外さずに。

> ⚠️ **1.2.0** – Beat Saber 1.40.8（1.42.3 でも）と OBS 33.0.3（1 台の PC、および LAN 上の別 PC の OBS）、Streamer.bot でテスト済み
> （[テスト結果](docs/TESTING.md)）。実際の公開配信中のテストはまだです。自己責任でご利用ください。

**ダウンロード:** [最新リリース](https://github.com/zhHighwayRacer03/SaberDeck/releases/latest)

| | |
|---|---|
| バージョン | 1.2.0 |
| ゲーム | Beat Saber **1.40.0 – 1.40.8** と **1.42.0 – 1.42.3**（PC VR、Steam/BSManager）– 1.40.0、1.40.8、1.42.3 でテスト済み、他バージョンは未テスト |
| OBS | 内蔵 **obs-websocket 5.x** サーバー付きの OBS Studio 28+ |
| 必要な Mod | BSIPA 4.3+、BeatSaberMarkupLanguage 1.12+、SiraUtil 3.2+ |
| ライセンス | SaberDeck License（ソース公開・非商用） |

## 機能

**メインメニュー → Mods → SaberDeck**（タブは 2 段）:

- **ダッシュボード** – 接続、OBS バージョン、現在のシーン、配信（LIVE＋時間）、録画、統計（FPS、CPU、ビットレート、
  スキップされたフレーム – 表示中のみ取得）。
- **クイック** – お気に入りのクイックアクションを状態付きの大きなボタンで表示（例:「ミュート」「REC」）、プライバシーモード。
- **シーン** – OBS の全シーン、コントローラーで切替（OBS の確認後に成功表示）。**スタジオモード**: プレビューシーンと
  トランジション。
- **音声** – 各入力のミュートと音量（dB）。**ソース** – 表示/非表示（グループ内も）。フィルター「表示: シーン / すべて」:
  現在のシーンで使われているもの（＋グローバル音声デバイス）だけ、またはすべて。
- **出力** – 配信、録画（一時停止/再開）、リプレイバッファ（保存）、仮想カメラ。配信の開始/停止と録画の停止は必ず確認します。
- **アクション** – 最大 10 ステップのクイックアクション: シーン切替、ミュート、ソース表示、録画、配信、リプレイバッファ、
  仮想カメラ、待機（0.1〜60 秒）。各ステップは OBS で確認され、最初に失敗したステップで停止します。配信や録画を開始/停止する
  アクションは必ず確認します。スクリプトやシェルコマンドは実行しません。
  **プライバシーモード**: 選んだシーンに切り替え、登録したものをミュート/非表示にし、終了時にそれだけを正確に元に戻します
  （設定したもの以外の非公開内容が隠れる保証はありません）。
- **自動化**（初期状態はオフ）– 「曲開始 / ポーズ / 再開 / クリア / 失敗 / 終了 → クイックアクションを実行」、テストモード付き。
  チャット連動や複雑な処理には BeatSaberPlus Chat Integrations の方が適しています。
- **パネル & HUD** – ポーズメニューのパネル（状態、プライバシー、お気に入り）と、曲中の任意のステータス HUD
  （LIVE/REC/プライバシー/OBS、任意で FPS/CPU/スキップされたフレーム/ビットレート）。移動可能（ロックアイコン）、
  メインメニューにも表示可能。ポーズ中のみ/曲の間ずっと表示を選択可能。表示先は **ヘッドセットのみ**（デスクトップ画面、
  Camera2、配信には映らない）、配信のみ、または両方。
- **1.2 の新機能:**
  - 設定に **メインマイク**: HUD にレベルを表示し、ミュート中は HUD とポーズパネルに「MIC ミュート」と表示。
  - オーディオとソースに **更新ボタン**（シーンには既にあり）– OBS からすべて再読み込み。
  - HUD、パネル、メニューがすぐに言語を切り替え（曲の後も）、設定リストはスクロール位置を保持。
  - 修正: **切り替え** モードの配信ステップがオフライン時に配信を開始するようになりました。
- **1.1 の新機能:**
  - HUD に**マイクレベル**（任意）: ピーク値（dB）付きのライブバー、入力を選択可能、ミュート時は「ミュート」と表示。
  - 配信中の HUD に**配信警告**: フレームのスキップ、ネットワークの混雑、再接続。コントローラーの振動は任意
    （初期状態はオフ、テストボタンあり）。
  - **曲ごとのチャプター**（初期状態はオフ）: 曲の開始時（曲名、アーティスト、マッパー、モード、難易度、長さ）と
    終了時（プレイ時間 / 長さ）にチャプターマーカー。OBS が Hybrid MP4/MOV で録画している場合のみ – SaberDeck は
    先に形式を確認し、合わない場合はオフのままです。
  - クイックアクションに**フィルター／メディアのステップ**: ソースフィルターのオン／オフ、メディアソースの
    再生／一時停止／停止／最初から再生。どちらもリストから選択。
  - **360° / 90° マップ:** ポーズパネルと HUD がゲームの HUD と同じようにプレイ方向に合わせて滑らかに回転
    （オプション、初期状態はオン）。
- **Streamer.bot**（任意、初期状態はオフ）– クイックアクションのステップで Streamer.bot のアクションを実行でき、
  Streamer.bot からクイックアクションの実行やプライバシーモードの切替もできます（許可した場合のみ）。
  [Streamer.bot](#streamerbot) を参照。
- **設定** – OBS プロファイル（例:「PC」「ノート PC」、それぞれ暗号化されたパスワード）、ホスト、ポート、パスワード、
  テスト/接続/切断、自動接続（初期状態はオフ）、自動再接続、言語、SaberDeck 全体のオン/オフ。
- **情報** – バージョン、GitHub・Discord（サポート＆コミュニティ）・Twitch・Ko-fi・Linktree へのリンク。

Beat Saber の **設定 → Mod Settings → SaberDeck** には同じ情報ページと Mod のオン/オフスイッチがあり、常にゲームの言語で表示されます。

その他: 安定した接続（タイムアウト、1〜30 秒での再接続、パスワード誤り時は再試行しない、古いデータの表示、OBS に
接続できない間は操作をロック）。SaberDeck が配信や録画を勝手に開始・停止することはありません。

**言語:** Beat Saber と同じ – English、Deutsch、Français、Español、日本語、한국어 – で、ゲームの言語に従います。
fr/es/ja/ko の翻訳は AI で作成されており、まだネイティブスピーカーによる確認を受けていません（[詳細](docs/LANGUAGES.md)）。

お遊び: **UwU English** と **Pirate English** – 設定 → 言語 で手動でのみ選択でき、自動では選ばれません。

## インストール

1. Mod マネージャー（BSManager / ModAssistant）で依存 Mod をインストール: **BSIPA、BeatSaberMarkupLanguage、SiraUtil**。
2. Beat Saber を閉じます。
3. [リリース](https://github.com/zhHighwayRacer03/SaberDeck/releases/latest) からゲームのバージョンに合った ZIP（`SaberDeck-1.2.0-bs1.40.0-to-1.40.8.zip` または `SaberDeck-1.2.0-bs1.42.0-to-1.42.3.zip`）をダウンロードし、Beat Saber のフォルダーに
   展開します（`SaberDeck.dll` は `Plugins` に入ります）。
4. ゲームを起動 → メインメニュー → **Mods**（左側）→ **SaberDeck**。

## OBS の設定

1. OBS → *ツール → WebSocket サーバー設定* → **WebSocket サーバーを有効にする**、ポート **4455**、**認証を有効にする**。
2. SaberDeck → *設定*: ホスト `127.0.0.1`（同じ PC）、ポート `4455`、*パスワードを使用* をオン。
3. パスワード: OBS でパスワード横の *接続情報を表示 → コピー*、VR で *パスワード* 横の **変更** → **貼り付け** → **適用**。
   パスワードは `***` としてのみ表示され、コピーして取り出すことはできません。
4. **テスト**、続いて **接続**。

LAN 内の別 PC の OBS: その PC の LAN IP（例: `192.168.1.20`）を入力し、その PC の Windows ファイアウォールで
プライベートネットワークのみ TCP 4455 を許可します。**ポート転送や外部公開は不要で、推奨しません。**

### 代替: ファイルでパスワードを設定

ゲームを閉じた状態で `<Beat Saber>\UserData\SaberDeck\SaberDeck.secrets.json` を次の内容で作成:

```json
{ "obsPasswordPlain": "あなたのOBSパスワード" }
```

次回起動時に SaberDeck が（アクティブなプロファイル用に）Windows ユーザー向けに暗号化（DPAPI）し、平文を削除します。

## 設定ファイル

| ファイル | 内容 |
|---|---|
| `UserData\SaberDeck\SaberDeck.json` | 設定、プロファイル（ホスト/ポート）、アクション、自動化 – 秘密情報なし、共有可 |
| `UserData\SaberDeck\SaberDeck.secrets.json` | 暗号化された OBS パスワード（プロファイルごと、この PC のあなたの Windows ユーザーでのみ有効） |

無効な設定ファイルは `SaberDeck.json.invalid-<日時>` としてバックアップされ、初期値に置き換えられます。古いバージョンは
自動的に移行されます。ログ: `Logs\SaberDeck\` – パスワード、認証データ、Windows ユーザー名は伏せられます。

### Streamer.bot

任意、初期状態はオフ。Streamer.bot で **Servers/Clients → WebSocket Server** を有効にします（既定 127.0.0.1:8080）。
SaberDeck では **設定 → Streamer.bot**: オンにして、ホスト/ポート、Streamer.bot が認証を使う場合はパスワードを入力
（OBS のパスワードと同様に暗号化して保存）。

- **SaberDeck → Streamer.bot:** クイックアクションに **Streamer.bot アクション** ステップを追加し、アクションを選びます。
  Streamer.bot がリクエストを受け付けた時点で成功です。アクションの内容は Streamer.bot 側で決まります。
- **Streamer.bot → SaberDeck**（スイッチ「Streamer.bot から SaberDeck を操作可能」、初期状態はオフ）:
  サブアクション *Core → C# → Execute C# Code* を追加します。例:

  クイックアクションを実行:

  ```csharp
  using System;

  public class CPHInline
  {
      public bool Execute()
      {
          // QUICK_ACTION_NAME をクイックアクションの名前に置き換えてください（大文字/小文字は区別しません）
          CPH.WebsocketBroadcastJson("{\"saberdeck\":\"run\",\"action\":\"QUICK_ACTION_NAME\"}");
          return true;
      }
  }
  ```

  プライバシーモードを切り替え:

  ```csharp
  using System;

  public class CPHInline
  {
      public bool Execute()
      {
          // on = オン、off = オフ、toggle = 切り替え
          CPH.WebsocketBroadcastJson("{\"saberdeck\":\"privacy\",\"state\":\"on\"}");
          return true;
      }
  }
  ```

  `run` はその名前のクイックアクションを実行し、`privacy` には `on`、`off`、`toggle` を指定します。配信や録画を
  開始/停止するクイックアクションと、プライバシーモードを **オフ** にする操作には、それぞれ専用の追加スイッチが必要です。
  コマンドは保留されません。OBS が未接続なら破棄されます。最後のコマンドと結果は設定に表示されます。

## ソースからビルド

必要なもの: Windows、[.NET SDK 8](https://dotnet.microsoft.com/download)（`winget install Microsoft.DotNet.SDK.8`）、
Git、Mod 導入済みの Beat Saber 1.40.x または 1.42.x（ビルドは指定したゲームフォルダーに合わせます）。NuGet パッケージは使いません。参照はゲームフォルダーから取得され、リポジトリには
含まれません。

```powershell
git clone https://github.com/zhHighwayRacer03/SaberDeck.git
cd SaberDeck
.\Build-SaberDeck.ps1 -BeatSaberDir "C:\path\to\Beat Saber" -Install    # ビルド・テスト・インストール（ゲームは閉じる）
.\Build-SaberDeck.ps1 -BeatSaberDir "C:\path\to\Beat Saber" -Package    # artifacts\SaberDeck-<version>-bs<ゲームバージョン>.zip
```

`-BeatSaberDir` の代わりに環境変数 `BEAT_SABER_DIR` も使えます。`-Install` は既存の `SaberDeck.dll` を
`UserData\SaberDeck\Backups` にバックアップし、他のファイルには触れません。[docs/TESTING.md](docs/TESTING.md) を参照。

### プロジェクト構成

```
src/SaberDeck/
  Core/          Unity 非依存のコード（テスト済み）: Obs/、Actions/、Automation/、StreamerBot/、Config/、Localization/、Logging/
  Platform/      BSIPA ログ、DPAPI、ゲーム言語、ゲームイベント、メインスレッドへの受け渡し
  Installers/    SiraUtil/Zenject のバインド（App、Menu、Player）
  UI/            メニュー画面、ポーズパネル、HUD、キーボード、BSML ビュー
  Resources/     言語テーブル（en、de、fr、es、ja、ko）、アイコン
tests/SaberDeck.Tests/      テストランナー＋模擬 obs-websocket / Streamer.bot サーバー
```

## トラブルシューティング

| 問題 | 確認事項 |
|---|---|
| SaberDeck ボタンがない | `Logs\_latest.log`: BSML と SiraUtil は読み込まれている？ ゲームは 1.40.x または 1.42.x で、対応する ZIP を使っている？ |
| 「OBS に接続できません」 | OBS は起動中？ WebSocket サーバーは有効？ ホスト/ポート/プロファイルは正しい？ ファイアウォール（LAN のみ）？ |
| 「認証に失敗しました」 | *接続情報を表示* のパスワードを使用。SaberDeck は誤ったパスワードで自動再試行しません。 |
| 「サーバーが obs-websocket 5 として応答しません」 | ポートが違うか、古い obs-websocket 4.x プラグイン。 |
| 一時停止が効かない | 録画を「配信と同じ」に設定した OBS は一時停止を無視します – 別のエンコーダーを使ってください。 |
| PC/ユーザー変更後にパスワードが消えた | DPAPI データは同じ Windows ユーザーでのみ有効です – 再入力してください。 |

## プライバシーと安全

- テレメトリやクラウドサービスはありません。PC/LAN から出るのは設定した OBS への接続だけです。
- SaberDeck はゲームプレイ、ノーツ、スコア、モディファイアを変更しません。OBS とだけ通信します。
- SaberDeck のメニューはデスクトップ/配信画面に映ることがあります。パスワードは表示されません。ポーズパネルと HUD は
  初期状態ではヘッドセット内のみ表示されます。
- Streamer.bot には、有効にした場合のみ、入力したホスト（既定: この PC）に接続します。

## ロードマップ

| バージョン | 内容 |
|---|---|
| 1.0.0 | 最初のリリース – 機能に記載のすべて |
| 1.1.0 | HUD のマイクレベルと配信警告、曲ごとのチャプター、フィルター／メディアのステップ、360°/90° の修正 |
| 1.2.0 | メインマイク設定、ジョーク言語、更新ボタン、言語とスクロールの修正、配信切り替えの修正 *（現行）* |
| 今後 | Issue による改善とアイデア |

## サポート

SaberDeck は無料です。開発を応援したい方は、Ko-fi から任意で支援できます:
[☕ ko-fi.com/zhhighwayracer03](https://ko-fi.com/zhhighwayracer03)

**ヘルプと連絡先:** 質問、不具合、アイデアは Discord（サポート＆コミュニティ）か GitHub の Issue へどうぞ。
[Discord](https://discord.gg/SN7ZnYY952) · [Twitch](https://www.twitch.tv/zhhighwayracer03) · [Linktree](https://linktr.ee/zhhighwayracer03)

## ライセンス

SaberDeck License © 2026 zhHighwayRacer03 – [LICENSE](LICENSE) を参照。概要:

- ✅ SaberDeck は無料で使用できます（配信・録画中も可、収益化の有無を問わず）。
- ✅ コードを変更し、変更したバージョンを自分のローカル環境で使用できます。
- ❌ SaberDeck や変更版を公開・再アップロード・共有しないでください – 配布は公式リポジトリとその BeatMods ページのみです（BSManager などのインストーラーはそこからインストールできます）。
- 💡 アイデアや改善は Issue またはプルリクエストで歓迎します。アップデートに含めるかは公式プロジェクトで決定されます。
- ❌ Mod 自体の販売や商用利用はできません。

この概要はライセンスそのものではありません。[LICENSE](LICENSE)（英語）が適用されます。Beat Saber、BSIPA、BSML、
SiraUtil、OBS は各権利者に帰属し、これらのファイルはこのリポジトリに含まれていません。
