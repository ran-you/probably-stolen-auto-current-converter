# Probably Stolen: Auto Current Converter

[深空当铺 / Probably Stolen](https://store.steampowered.com/app/4348910) 的 mod：自动电流转换器。
A mod for the game [Probably Stolen](https://store.steampowered.com/app/4348910).

**[Steam 创意工坊 / Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3841183726)**

## 中文

点击睡袋之后、营业结束界面弹出之前，自动检查机器里的所有电流转换器：机器今晚需要工作就打开，不需要就关闭，省下夜间电费。

- 游戏中按 **F4** 打开设置，每条规则都可以改；快捷键可在 选项 > 按键绑定 中修改。
- 设置界面跟随游戏语言（中文 / 英文）。
- 只修改电流转换器的开关状态，不需要任何额外权限。
- 完整规则见 [workshop/description.txt](workshop/description.txt)。

## English

After you click the Sleeping Bag and before the End of Day panel opens, the mod checks every Current Converter inside a machine. It turns the converter on if the machine will work tonight and off if it won't, which saves nightly power costs.

- Press **F4** in game for settings. Every rule can be changed, and the key can be rebound in Options > Key Binds.
- The settings window follows the game language (Chinese or English).
- It only changes Current Converter on/off states and needs no capabilities.
- Full rules: [workshop/description.txt](workshop/description.txt).

## 编译 / Build

需要 Windows、.NET Framework 4 自带的 `csc.exe`，以及已安装的游戏。先把 `build.ps1` 里的 `$game` 改成你的游戏目录。
Requires Windows, the `csc.exe` that ships with .NET Framework 4, and an installed copy of the game. Set `$game` in `build.ps1` to your game folder first.

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1 -Install
```

`-Install` 会把 mod 复制到游戏的 `Mods` 文件夹。/ `-Install` copies the mod into the game's `Mods` folder.

## 文件 / Files

| 路径 / Path | 内容 / Contents |
|---|---|
| `src/` | 源码、manifest、封面图 / source, manifest, preview image |
| `build.ps1` | 编译和本地安装 / build and local install |
| `publish.ps1` | 用 steamcmd 上传到创意工坊 / upload to the Workshop with steamcmd |
| `workshop/description.txt` | 创意工坊说明 / Workshop description |
| `tools/make_preview.ps1` | 生成封面图 / draws the preview image |

本仓库不包含游戏的源码或素材。/ This repository contains no game source code or assets.

## 许可证 / License

[MIT](LICENSE)。只适用于本仓库的内容，不包括游戏本身。/ Covers this repository only, not the game itself.
