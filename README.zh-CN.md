![Melvor2Aurora · Localization / 多语言与简洁提示](media/cover.png)

# Melvor2Aurora-Localization

**01 / Localization & Plain Prompts · 多语言与简洁提示**
[English](#english) · [简体中文](#简体中文) · [Downloads / 下载](https://github.com/transbot/Melvor2Aurora-Localization/releases/tag/v0.1.0)

## 简体中文

为《梅尔沃放置 2》新增十种语言，并修订官方英文、简体和繁体中文。首次启动时可以直接选语言，之后也可进入**设置 → 语言**切换。页面下方的**简洁提示**默认关闭。开启后，战斗中的玩笑话会换成“未命中”等直接提示。

**新增语言** · 法语、意大利语、德语、西班牙语、日语、韩语、葡萄牙语（葡萄牙和巴西）、俄语、土耳其语。

每套语言包匹配游戏 0.11.9-alpha.7 的 11,916 条文本。游戏已提供的语言优先。模组还会根据角色名调整韩语助词和土耳其语词尾，为长标签换行，并在中文界面保留 K/M/B/T 数量缩写。偏好设置单独保存。

### 选择一个安装包

| 文件后缀 | 适用场景 |
|---|---|
| **win64.zip** | 推荐 Windows Steam 玩家使用。自带安装器，无需另装加载器。已安装 Melvor Mod Loader 时会自动识别。 |
| **mml.zip** | 仅供已安装 Melvor Mod Loader（MML）的玩家手动安装。 |

先退出游戏。使用 **win64** 包时，解压到游戏目录之外，双击 `install.cmd`，选择要安装的游戏版本。也可以在 CMD 中运行 `install.cmd "C:\Games\Melvor Idle 2"`，把示例路径换成包含 `Melvor2.exe` 的目录。请保留解压文件以便卸载。

手动安装 **MML** 包时，只将压缩包里的 `mods` 文件夹复制到游戏目录。两个 DLL 应位于 `mods/AuroraLanguages/`。两个包不要混装，同一语言包也不要重复安装。

### 卸载与更新

先切回游戏内置语言并退出游戏。安装器用户运行 `uninstall.cmd`。手动安装 MML 包的用户只需移除该模组目录中的 `AuroraLanguages.Core.dll` 和 `AuroraLanguages.MMLAdapter.dll`。更换安装方式前先卸载。游戏用户数据目录中的 `mods/aurora_languages/settings.json` 会保留。

### 兼容性与反馈

Windows x64 · 游戏 0.11.9-alpha.7 · 模组 0.1.0。安装包使用 Steam 版游戏程序集编译，运行测试使用隔离的离线构建。MML 已通过接口测试，尚未验证真实 MML 环境及 Steam 云同步。安装模组前建议备份存档。

译文使用了 AI 辅助，欢迎母语玩家[提交修订建议](https://github.com/transbot/Melvor2Aurora-Localization/issues)。请注明语言、所在界面、当前译文、建议译法和语境。截图请遮挡个人信息和角色名。

## English

Add ten languages to **Melvor Idle 2** and improve the built-in English and Chinese text. Pick a language during setup or go to **Settings → Language**. Turn on **Plain Prompts** there if you prefer direct wording such as “Miss” in place of joke messages. It starts off.

**Added languages** · Français · Italiano · Deutsch · Español · 日本語 · 한국어 · Português (Portugal) · Português (Brasil) · Русский · Türkçe

Each pack matches 11,916 entries in game version 0.11.9-alpha.7. Official languages take priority. The mod adjusts Korean particles and Turkish suffixes around character names, wraps longer labels, and keeps compact K/M/B/T units in Chinese. It stores preferences separately from character saves.

### Choose one download

| File | Who should use it |
|---|---|
| **win64.zip** | Recommended for Windows Steam players. Includes an installer and works without a separate loader. Detects an existing Melvor Mod Loader installation. |
| **mml.zip** | Manual installation only. Requires Melvor Mod Loader (MML). |

Close the game first. For **win64**, extract the archive outside the game folder, double-click `install.cmd`, then select the intended game installation. To specify a path in CMD, run `install.cmd "C:\Games\Melvor Idle 2"` using the folder containing `Melvor2.exe`. Keep the extracted files for uninstallation.

For **MML**, copy only the archive’s `mods` folder into the game directory. Both DLLs should be under `mods/AuroraLanguages/`. Do not combine packages or install another copy of the same language pack.

### Remove or update

Switch to a built-in language and close the game. Run `uninstall.cmd` for the installer version. For manual MML installs, remove only `AuroraLanguages.Core.dll` and `AuroraLanguages.MMLAdapter.dll` from the mod folder. Uninstall before switching installation methods. Preferences stay in `mods/aurora_languages/settings.json` under the game's user data directory.

### Compatibility and feedback

Windows x64 · Game 0.11.9-alpha.7 · Mod 0.1.0. The Windows packages were built against the Steam game assemblies. Gameplay checks used an isolated offline build. MML was checked against its interface contract. Live MML and Steam Cloud sync have not been verified. Back up your saves before modding.

Translations were prepared with AI assistance and may need native-speaker edits. [Suggest a correction](https://github.com/transbot/Melvor2Aurora-Localization/issues) with the language, screen, current wording, suggested wording and context. Please hide personal details and character names in screenshots.

## Roadmap / 后续计划

Native-speaker corrections and game updates come first. Future standalone ideas include Homestead reminders, Combat loadout checks and Quest material lists.

优先跟进母语玩家反馈和游戏更新。后续独立模组的候选功能包括农牧提醒、战斗配装检查和任务材料清单。

## Build / 源码构建

Use .NET 10 SDK, PowerShell 7, Python 3 and your own game files. Replace the sample path with your managed directory.

需要 .NET 10 SDK、PowerShell 7、Python 3 和本机游戏文件。请将示例路径替换为本机游戏程序集目录。

```powershell
pwsh -File ./build.ps1 -ManagedDir "C:\Games\Melvor Idle 2\data_GamesByMalcs.Melvor2_windows_x86_64"
pwsh -File ./tests/install.ps1
```

[MIT](LICENSE) · Unofficial community add-on. Game content and trademarks belong to their respective owners.
非官方社区模组。游戏内容和商标归各自权利人所有。
