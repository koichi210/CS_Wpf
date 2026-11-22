# ScreenSaver

WPF で作ったスクリーンセーバー。絵や時計がゆっくり動き続けるので、画面の焼き付き防止になる。

## 絵柄

| 絵柄 | 内容 |
|---|---|
| 時計＋グラデーション | 大きなデジタル時計が画面の中をゆっくり跳ね返りながら漂う。背景は色がゆっくり移り変わるグラデーション |
| 星空ワープ | 星が奥から手前へ流れてくる。小さめの時計を重ねることもできる |
| ふわふわバブル | シャボン玉が下からふわふわ昇っていく。小さめの時計を重ねることもできる |

設定画面で選べるもの: 絵柄 / スピード(1〜10) / 24時間表示 / 秒を表示 / 日付を表示 / 星空・バブルにも時計を重ねる。
設定画面の左に見本が出て、変えるとすぐ反映される。

- マルチモニター対応(モニターごとに全画面ウィンドウを出す)
- マウスを少し(10ピクセルより大きく)動かす・クリック・ホイール・キーのどれかで終了

## インストール方法

`.scr` は名前が違うだけの exe なので、Release の exe を `.scr` にしてコピーし、右クリックでインストールする。

1. 置き場所のフォルダを作り、`ScreenSaver.exe` を **`ScreenSaver.scr` という名前で**、`Newtonsoft.Json.dll` は**そのまま**コピーする
   (設定の読み書きに使うので、`.scr` と同じフォルダに必ず置く)。
   PowerShell なら、このリポジトリの `ScreenSaver` フォルダで:

   ```powershell
   $dest = "$env:LOCALAPPDATA\Programs\ScreenSaver"
   New-Item -ItemType Directory -Force $dest | Out-Null
   Copy-Item ".\ScreenSaver\bin\Release\ScreenSaver.exe" "$dest\ScreenSaver.scr"
   Copy-Item ".\ScreenSaver\bin\Release\Newtonsoft.Json.dll" $dest
   explorer $dest
   ```

2. 開いたフォルダで `ScreenSaver.scr` を右クリック →「インストール」
   (Windows 11 では右クリック →「その他のオプションを確認」→「インストール」)。
3. 「スクリーンセーバーの設定」画面が開き、`ScreenSaver` が選ばれた状態になる。待ち時間を決めて「OK」。
   「設定」ボタンで絵柄やスピードを変えられる。「プレビュー」で全画面の確認もできる。

### 注意

- インストールすると、その `.scr` の場所が Windows に登録される。**インストール後に `.scr` を移動・削除しない**
  (移動したら、移動先でもう一度「インストール」する)。
- 新しいバージョンにするときは、同じ場所に `.scr` と `Newtonsoft.Json.dll` を上書きコピーするだけでよい
  (スクリーンセーバーが動いている間は上書きできないので、止まっているときに)。
- `C:\Windows\System32` に置くと「スクリーンセーバーの設定」の一覧に出るようになるが、管理者権限が要り、
  `Newtonsoft.Json.dll` も一緒に置く必要があるのでおすすめしない。上の手順なら一覧に無くても使える。

## アンインストール

1. 「スクリーンセーバーの設定」で別のスクリーンセーバー(または「(なし)」)を選んで「OK」。
2. 置き場所のフォルダ(上の例なら `%LOCALAPPDATA%\Programs\ScreenSaver`)を削除する。
3. 設定ファイルも消すなら `%LOCALAPPDATA%\ScreenSaver` を削除する。

## 設定の保存先

`%LOCALAPPDATA%\ScreenSaver\ScreenSaver.json`(設定画面の左下にも表示される)。
_Common の `UserDataLocation` の仕組みで、`.scr`(exe)と同じフォルダに保存先を書いた `DataFolder.txt` が作られる
(書き込めない場所に置いた場合は作られないだけで、動作には影響しない)。

## 起動引数(Windows が渡してくるもの)

| 引数 | 動作 |
|---|---|
| `/s` | 全モニターに全画面で表示 |
| `/c` / `/c:HWND` / 引数なし | 設定画面(HWND があればその画面の手前に出す) |
| `/p HWND` / `/p:HWND` | 「スクリーンセーバーの設定」の小さいモニター絵の中にプレビューを描く(親が閉じたら終了) |
| `/a` | 昔のパスワード設定。何もせず終了 |

大文字(`/S`)や `-s` でも受け付ける。

## 開発

- ビルド: VS2019 の MSBuild で `ScreenSaver.sln` を Debug / Release ビルド(旧形式 csproj、.NET Framework 4.5)
- テスト: `Tests\ScreenSaver.Tests`(MSTest)。引数の解析・設定の保存/読み込み・動きの計算・設定画面の操作・各絵柄の描画を確かめている
- 主なファイル
  - `Logic.cs` … 引数の解析・設定と保存・動き(跳ね返り/星/シャボン玉)・色・時計の文字・マウス移動の判定(画面に依存しない部分)
  - `Scenes.cs` … 各絵柄の描画(`SceneHost` が毎フレーム描く)
  - `SaverWindow.cs` … `/s` のモニター1枚ぶんの全画面ウィンドウ
  - `PreviewHost.cs` … `/p` のプレビュー(親ウィンドウの子ウィンドウとして描く)
  - `SettingsWindow.xaml` … 設定画面
