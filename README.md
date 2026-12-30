# 乗換 Metro (Norikae Metro)

2013 年に提供開始された Windows Phone 向け『乗換NAVITIME』の画面構成・操作感をイメージして作成した、Windows 10 Mobile 向け非公式・個人開発の乗換案内 UWP アプリ（`1.0.1.0`）です。

![icon](Assets/Square150x150Logo.png)

> 本プロジェクトは株式会社ナビタイムジャパン、LINE ヤフー株式会社、ハートレイルズ株式会社とは一切関係ありません。各社の商標・ロゴは使用していません。API キー不要の公開エンドポイントを利用しているため、配信元の仕様変更により動作しなくなる場合があります。

## スクリーンショット（Lumia 950 実機）
| 乗換検索 | ルート詳細・途中停車駅 | 鉄道運行状況 |
| :---: | :---: | :---: |
| <img src="docs/screenshots/search.jpg" alt="乗換検索" width="240" /> | <img src="docs/screenshots/route.jpg" alt="ルート詳細" width="240" /> | <img src="docs/screenshots/status.jpg" alt="鉄道運行状況" width="240" /> |

## 主な機能
- **乗換検索**: 出発（シアン）/ 経由駅追加 / 到着（マゼンタ）・駅名サジェスト・`⇄` 入替・日時/時刻種別（出発/到着/始発/終電）・検索条件（到着が早い順 / 乗換回数順 / 料金が安い順）
- **ルート結果**: `ルート1 / ルート2 / ルート3` ピボット・`早 / 楽 / 安` バッジ・所要時間・乗換回数・運賃・発着番線・途中停車駅展開・各駅時刻表リンク・`☆` お気に入り登録
- **路線図**: 首都圏主要 5 路線（山手・中央・京浜東北・銀座・丸ノ内）初期描画＋全国の都道府県／路線選択・ズーム／パン・駅タップ時の黒半透明ポップアップ（`出発駅` / `到着駅` / `時刻表`）
- **時刻表**: 駅検索 → 路線・方面選択 → `平日 / 土曜 / 休日` 切替・ライムグリーンの時台バッジ・種別色分け・`始発` バッジ・番線表示
- **運行情報**: 全国 8 エリアの鉄道運行状況（遅延・運転見合わせ／平常運転）と更新時刻
- **履歴 / ブックマーク**: ローカル保存（`saved_searches.json`）、`★ / ☆` 切替、ワンタップ再検索、削除
- **クラシック Metro UI**: ピッチブラック（`#000000`）背景・ライムグリーン（`#8CC63F`）アクセント・UWP 標準 `CommandBar`（`BottomAppBar`＋`SecondaryCommands`）

## 使用データソース（API キー不要）
- [HeartRails Express API](https://express.heartrails.com/api.html): 駅名サジェスト・都道府県／路線／駅座標
- Yahoo!乗換案内（`transit.yahoo.co.jp` 公開ページ）: 乗換ルート・時刻表・鉄道運行情報

## 対応環境
- Windows 10 Mobile 1703 / 1709（`MinVersion="10.0.15063.0"` / ARM）
- 対象ビルド確認端末: Microsoft Lumia 950 (W10M 1709)

## インストール
1. [Releases](../../releases) から `NorikaeMetro.appx` をダウンロード
2. 開発者モードを有効にする
3. `WinAppDeployCmd.exe` または Device Portal 等からインストール

※ 配布の `.appx` はローカル自己署名証明書で署名されています。端末環境によっては自身の証明書で再署名してインストールしてください。

## ビルド環境
- Visual Studio 2017/2019/2022（UWP 開発ワークロード）または Build Tools
- Windows 10 SDK（`10.0.17763.0`）＋ Windows Mobile Extensions for the UWP
- `.NET Native`（`Release|ARM`）
