![Melvor2Aurora · Localization / 多语言与简洁提示](media/cover.png)

# Melvor2Aurora-Localization

**01 / Localization & Plain Prompts · 多语言与简洁提示 · v0.1.2**
[English](#english) · [简体中文](#简体中文) · [Screenshots / 游戏截图](#screenshots) · [Downloads / 下载](https://github.com/transbot/Melvor2Aurora-Localization/releases/latest) · [Source / 源码](https://github.com/transbot/Melvor2Aurora-Localization)

## English

Add ten languages to **Melvor Idle 2** and improve the built-in English and Chinese text. Pick a language during setup or go to **Settings → Language**. Turn on **Plain Prompts** there if you prefer direct wording such as “Miss” in place of joke messages. Plain Prompts is off by default.

**Added languages** · Français · Italiano · Deutsch · Español · 日本語 · 한국어 · Português (Portugal) · Português (Brasil) · Русский · Türkçe

Each pack matches 11,916 entries in game version 0.11.9-alpha.7. Official languages take priority. The mod adjusts Korean particles and Turkish suffixes around character names, wraps longer labels, and keeps compact K/M/B/T units in Chinese. It stores preferences separately from character saves.

### Screenshots

Captured with v0.1.1. Select an image to view it at full size. [Gallery on GitHub](https://github.com/transbot/Melvor2Aurora-Localization/tree/main/media/screenshots)

| Language selection · 13 languages | 简体中文 · Plain Prompts |
| :---: | :---: |
| [![The first launch menu lists all 13 languages](media/screenshots/01-Language-Selection.png)](media/screenshots/01-Language-Selection.png) | [![Plain Prompts enabled at the bottom of Settings → Language in Simplified Chinese](media/screenshots/07-Simplified-Chinese-Plain-Prompts.png)](media/screenshots/07-Simplified-Chinese-Plain-Prompts.png) |

| 日本語 · Quests | 한국어 · Woodcutting |
| :---: | :---: |
| [![Quest objectives and dialogue in Japanese](media/screenshots/02-Japanese-Quests.png)](media/screenshots/02-Japanese-Quests.png) | [![Trees and woodcutting rewards in Korean](media/screenshots/03-Korean-Woodcutting.png)](media/screenshots/03-Korean-Woodcutting.png) |

<details>
<summary>More screenshots · Combat, Fletching, Mining and language settings</summary>

| Deutsch · Combat | Français · Fletching |
| :---: | :---: |
| [![Combat stats and equipment in German](media/screenshots/04-German-Combat.png)](media/screenshots/04-German-Combat.png) | [![Fletching recipes and materials in French](media/screenshots/05-French-Fletching.png)](media/screenshots/05-French-Fletching.png) |

| Español · Mining | Português (Brasil) · Settings |
| :---: | :---: |
| [![Mining rewards and unlock requirements in Spanish](media/screenshots/06-Spanish-Mining.png)](media/screenshots/06-Spanish-Mining.png) | [![Brazilian Portuguese selected in the language settings](media/screenshots/08-Brazilian-Portuguese-Settings.png)](media/screenshots/08-Brazilian-Portuguese-Settings.png) |

</details>

### Install on Windows

1. Back up your saves and close the game. [Download the Windows installer](https://github.com/transbot/Melvor2Aurora-Localization/releases/latest) (the file ending in `win64.zip`). No separate loader is required.
2. Extract the entire ZIP to its own folder outside the game directory. Keep the folder for removal.
3. Double-click `install.cmd`. The installer **automatically searches your Steam libraries** for Melvor Idle 2.

   - **One installation** — Check the path and press **Enter** to confirm.
   - **Several installations** — Type the number next to the version you play (Retail or Playtest) and press **Enter**. Pressing **Enter** alone cancels.
   - **Your game isn't listed** — In your Steam Library, right-click the game and choose **Manage → Browse local files**. Copy the path to the folder containing `Melvor2.exe`. If other installations are listed, type `M` and press **Enter** first. Paste the path at the folder prompt and press **Enter**.

4. Start the game normally. Open **Settings → Language** to choose a language or enable **Plain Prompts**.

Prefer Command Prompt? In the extracted folder, run `install.cmd "C:\Games\Melvor Idle 2"`, replacing the example path with the folder containing `Melvor2.exe`.

### Update or uninstall

Each Aurora module includes the shared startup component. Install modules in any order, each from its own folder. To update, close the game and run the new package’s `install.cmd`. To remove this module, switch to a built-in language, exit the game and run its `uninstall.cmd`. It also searches your Steam libraries. Confirm the same game installation. Other registered modules keep working. The last uninstall removes the shared component. Preferences remain in `mods/aurora_languages/settings.json` under the game’s user data directory.

**Repair after a game update.** If Aurora startup files go missing after a game update, close the game and run the installer again from the same complete package. It can restore a missing startup DLL when its fingerprint matches the installation record. If you prefer to remove the module, run the uninstaller. Reinstall any remaining module if prompted. If existing files have changed or the registration is missing, keep the files and check the error before proceeding. The original v0.1.1 download predates this fix.

**Upgrading from 0.1.0?** Remove that version using its original installation method first. If another loader controls game startup, the installer stops without replacing it. Do not delete game files or overwrite `override.cfg` by hand.

### Compatibility and feedback

Windows x64 · Game 0.11.9-alpha.7 · [Latest download](https://github.com/transbot/Melvor2Aurora-Localization/releases/latest). We compile against Windows Steam assemblies and run integration tests in an isolated environment. Steam Cloud sync has not been tested.

Translations were prepared with AI assistance and may need native-speaker edits. [Suggest a correction](https://github.com/transbot/Melvor2Aurora-Localization/issues) with the language, screen, current wording, suggested wording and context. Please hide personal details and character names in screenshots.

## 简体中文

为《梅尔沃放置 2》新增十种语言，并修订官方英文、简体和繁体中文。首次启动时可以直接选语言，之后也可进入**设置 → 语言**切换。页面下方的**简洁提示**默认关闭。开启后，战斗中的玩笑话会换成“未命中”等直接提示。

**新增语言** · 法语、意大利语、德语、西班牙语、日语、韩语、葡萄牙语（葡萄牙和巴西）、俄语、土耳其语。

每套语言包匹配游戏 0.11.9-alpha.7 的 11,916 条文本。游戏已提供的语言优先。模组还会根据角色名调整韩语助词和土耳其语词尾，为长标签换行，并在中文界面保留 K/M/B/T 数量缩写。偏好设置单独保存。

### Windows 安装

1. 备份存档并退出游戏。[下载 Windows 安装包](https://github.com/transbot/Melvor2Aurora-Localization/releases/latest)，选择文件名以 `win64.zip` 结尾的文件。无需另装加载器。
2. 将整个压缩包解压到游戏目录外的独立文件夹。保留解压后的文件夹，方便以后卸载。
3. 双击 `install.cmd`。安装程序会**自动查找 Steam 游戏库**中的《梅尔沃放置 2》。

   - **只找到一份**：确认目录无误，直接按**回车**。
   - **找到多份**：输入平时玩的版本（正式版或 Playtest 测试版）前面的编号，再按**回车**。不输入编号直接回车会取消操作。
   - **没找到你玩的版本**：在 Steam 库中右键点击游戏，选择**管理 → 浏览本地文件**，复制包含 `Melvor2.exe` 的文件夹路径。若列出了其他版本，先输入 `M` 并按回车。看到输入目录的提示后，粘贴路径并按回车。

4. 正常启动游戏，在**设置 → 语言**中切换语言或开启**简洁提示**。

习惯用命令提示符的玩家也可以在解压目录中运行 `install.cmd "C:\Games\Melvor Idle 2"`，把示例路径换成包含 `Melvor2.exe` 的目录。

### 更新与卸载

每个 Aurora 模块都自带共享启动组件。各模块分开解压，安装顺序不限。更新时，退出游戏后运行新版的 `install.cmd`。卸载本模块前，请先切回游戏内置语言，退出游戏后运行本模块的 `uninstall.cmd`。卸载程序也会自动查找游戏，请确认选中当初安装的那一份。其他已登记的模块仍可使用，最后一个模块卸载时会一并移除共享启动组件。游戏用户数据目录中的 `mods/aurora_languages/settings.json` 会保留。

**游戏更新后的修复。** 游戏更新后若缺少 Aurora 启动文件，请退出游戏，用当初安装的完整包重新安装。安装程序会核对登记记录，只补回与记录一致的启动 DLL。也可以直接卸载本模块。若提示其他模块仍缺少启动文件，请用保留模块的原安装包重新安装。已有文件被改动或登记记录丢失时，请保留报错信息。原版 v0.1.1 安装包不含这项修复。

**从 0.1.0 升级？** 请先按原安装方式卸载旧版。若游戏已由其他加载器启动，安装程序会停止并保留原文件。请勿手动删除游戏文件或覆盖 `override.cfg`。

### 兼容性与反馈

Windows x64 · 游戏 0.11.9-alpha.7 · [下载最新版](https://github.com/transbot/Melvor2Aurora-Localization/releases/latest)。使用 Windows Steam 版游戏程序集编译，在隔离环境中进行集成测试。尚未验证 Steam 云同步。

译文使用了 AI 辅助，欢迎母语玩家[提交修订建议](https://github.com/transbot/Melvor2Aurora-Localization/issues)。请注明语言、所在界面、当前译文、建议译法和语境。截图请遮挡个人信息和角色名。

## Roadmap / 后续计划

Native-speaker corrections and game updates come first. Future standalone ideas include Homestead reminders, Combat loadout checks and Quest material lists.

优先跟进母语玩家反馈和游戏更新。后续独立模组的候选功能包括农牧提醒、战斗配装检查和任务材料清单。

## Build / 源码构建

Use a .NET SDK that targets net10.0, PowerShell 7, Python 3.10 or later and your own game files. Replace the sample path with your managed directory. [Rebuild and verify the nine v0.1.1 files](https://github.com/transbot/Melvor2Aurora-Localization/blob/main/docs/verify-v0.1.1.md).

需要支持 net10.0 的 .NET SDK、PowerShell 7、Python 3.10 或更新版本和本机游戏文件。请将示例路径替换为本机游戏程序集目录。[重建并核验 v0.1.1 的九个文件](https://github.com/transbot/Melvor2Aurora-Localization/blob/main/docs/verify-v0.1.1.md)。

```powershell
pwsh -File ./build.ps1 -ManagedDir "C:\Games\Melvor Idle 2\data_GamesByMalcs.Melvor2_windows_x86_64"
pwsh -File ./tests/install.ps1
pwsh -File ./tests/modules.ps1
pwsh -File ./tests/runtime.ps1 -ManagedDir "C:\Games\Melvor Idle 2\data_GamesByMalcs.Melvor2_windows_x86_64"
python -X utf8 -B -m unittest discover -s tests
```

The tests use temporary directories. They check module registration, both installation orders, rollback and the game startup method signature. The current source builds one installer with a file manifest. The installer stops if two copies of the same runtime version differ. Re-extract a complete, matching package if this happens.

测试使用临时目录，检查模块登记、两种安装顺序、失败回滚和游戏入口方法签名。当前源码只生成一个安装包，内含文件校验清单。同版本启动组件的内容不一致时，安装会停止。遇到这种情况，请重新解压完整且版本匹配的安装包。

## Contributions and rights / 参与修订与权利说明

Edit translations in this repository under [Localization/Packs](src/AuroraLanguages.Core/Localization/Packs). Keep keys, placeholders and plural forms intact. Run the following from the project root with Python 3.10 or later. The first command validates your edits and updates the file list in `docs/catalogue-sha256.json`. Review the diff and include that file with your translation in a pull request. The checks on GitHub are read-only.

请在本仓库的 [Localization/Packs](src/AuroraLanguages.Core/Localization/Packs) 中修订译文。保留原有的键、占位符和复数形式。在项目根目录用 Python 3.10 或更高版本运行下列命令。第一条命令会在校验通过后更新 `docs/catalogue-sha256.json`。请核对差异，将清单和译文一起提交到 PR。GitHub 只运行检查。

```shell
python -X utf8 -B tests/check.py --update-manifest
python -X utf8 -B tests/check.py
git diff
```

Review proposed catalogue changes before merging. Include the language, location in the game and suggested wording. Please keep account details and save data out of reports. A validation check covers text keys, plural forms and formatting. Native speakers still need to review meaning and tone.

合并语言资源修订前，请核对游戏语境。反馈时请附语言、出现位置和建议译法，隐去账号信息和存档数据。自动检查覆盖文本键、复数形式和格式，语义与语气仍需母语玩家审校。

[MIT](LICENSE) applies to the project's own code. The correction tables quote game messages. The additional language packs contain community translations based on game text. The game, original text, trademarks and third-party artwork remain with their respective rights holders. Check the rights to translations and cover artwork separately before reusing them. This is an unofficial community add-on.

本项目自编代码采用 [MIT 许可证](LICENSE)。勘误表引用游戏原文，补充语言包包含基于游戏文本制作的社区译文。游戏、原文、商标及第三方美术素材的权利归各自权利人所有。复用译文和封面图前，请分别核实授权。本项目为非官方社区模组。
