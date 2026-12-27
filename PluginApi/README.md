# GameCont.PluginApi

[GameCont](https://github.com/upnt/GameCont) のプラグインを作るためのライブラリです。

- 作り方: [拡張方法](https://upnt.github.io/GameCont/articles/extending.html)
- ひな形: [GameCont-plugin-template](https://github.com/upnt/GameCont-plugin-template)

`plugin.json` のあるプロジェクトで次のコマンドを実行すると、配布用の zip ができます。

```powershell
dotnet build -c Release -t:PackPlugin
```
