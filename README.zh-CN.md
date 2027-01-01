<p align="right">🌐 <a href="README.md">English</a> · <b>简体中文</b> · <a href="README.uk.md">Українська</a></p>

<div align="center">

<img src="docs/images/icon.svg" width="88" height="88" alt="">

# WinContextMenuEditor

**整理 Windows 11 的右键菜单，让它合你的心意。**

免费的开源应用，显示每个程序往菜单里加了什么。<br>
禁用从来不用的菜单项，添加自己的命令，所做的更改随时可以撤消。

[![构建和测试](https://github.com/Qyperion/WinContextMenuEditor/actions/workflows/verify.yml/badge.svg?branch=main)](https://github.com/Qyperion/WinContextMenuEditor/actions/workflows/verify.yml)
[![Windows 11](https://img.shields.io/badge/Windows-11-0078D4)](docs/install.md#what-you-need)
[![12 种语言](https://img.shields.io/badge/%E8%AF%AD%E8%A8%80-12-0E7C9B)](#-语言)
[![测试：5,900 多项](https://img.shields.io/badge/%E6%B5%8B%E8%AF%95-5%2C900%2B-2F9E44)](CONTRIBUTING.md#build-run-and-test)
[![.NET 11](https://img.shields.io/badge/.NET-11-512BD4?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com)
[![许可证：MIT](https://img.shields.io/badge/%E8%AE%B8%E5%8F%AF%E8%AF%81-MIT-E0A63A)](LICENSE)

**[👀&nbsp;看看效果](#-看看效果)** · **[🚀&nbsp;安装](#-安装)** · **[🔒&nbsp;安全](#-放心试用)** · **[🆚&nbsp;对比](#-与其他工具对比)** · **[❓&nbsp;常见问题](#-常见问题)** · **[📚&nbsp;文档](#-文档)**

<a href="docs/features.md"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/hero-dark.webp"><img src="docs/images/hero-light.webp" width="830" alt="“文件”页面：每个菜单项都有开关；旁边是真实的右键菜单，其中有一个自定义的子菜单"></picture></a>

</div>

## ✨ 功能

- 🧹 **两种菜单在同一页。** 现代菜单，以及通过“显示更多选项”打开的经典菜单，涵盖文件、文件夹、桌面、驱动器等。每个菜单项都有开关。
- 🙋 **只对你生效。** 程序添加的菜单项可以只为自己禁用。其他用户不受影响，而且几乎用不到管理员权限。
- ⌨️ **或者仅在按住 Shift 时显示。** 很少用的命令平时不出现，按住 Shift 才会显示。
- ➕ **自己的命令，** 两种菜单都能加，可以有图标和子菜单，保存前还能先试运行。另有 67 个现成命令可以直接添加。
- ⏱️ **找出拖慢菜单的项目。** 一次测量所有菜单，指出它们在等什么。
- 🔔 **留意新菜单项。** 有程序添加菜单项时通知你，需要的话还可以自动禁用。
- ↩️ **撤消。** 每项更改都在历史记录里。备份则把所有菜单保存到一个文件中。
- 🧩 **特殊菜单也能编辑：** “新建”、“发送到”、“打开方式”，以及 Win+X（右键单击“开始”按钮时的菜单）。

## 🪄 前后对比

<a href="docs/features.md#turn-off-and-on"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/before-after-dark.webp"><img src="docs/images/before-after-light.webp" width="830" alt="一张照片的右键菜单。之前：15 行。之后：8 行，其中一行是包含四个自定义命令的子菜单"></picture></a>

同一张照片的真实菜单：之前 15 行，之后 8 行，其中一行是你自己添加的子菜单。

## 👀 看看效果

### 🧹 禁用从来不用的菜单项

**建议**页面收录了 53 个很多人用不到的菜单项，并说明禁用后会失去什么，或者如何用别的方式做同样的事。勾选后点一下按钮，就能在两种菜单中同时禁用它们。

<a href="docs/features.md#keep-it-tidy"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/suggestions-dark.webp"><img src="docs/images/suggestions-light.webp" width="830" alt="建议：使用 Clipchamp 进行编辑、播放到设备、授予访问权限、包含到库中，每一项都说明了没有它时该怎么做"></picture></a>

某个命令只是偶尔用到？可以让经典菜单[仅在按住 Shift 时显示它](docs/menus.md#show-an-item-only-with-shift)。

### ⏱️ 找出菜单变慢的原因

**速度**页面一次测量图片、文档、压缩文件、文件夹和桌面的所有菜单，列出最耗时的项目，用不到的可以当场禁用。

<a href="docs/menus.md#find-what-makes-the-menu-slow"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/speed-dark.webp"><img src="docs/images/speed-light.webp" width="830" alt="“速度”页面：Edit with Clipchamp 最耗时，首次为 138 毫秒，随后是 Open in Terminal、Edit in Notepad、Edit with Notepad++ 和 Scan with Microsoft Defender，每一项前面都有复选框"></picture></a>

也可以把自己的文件拖到窗口中：你会看到它的菜单、每个菜单项的来源，以及菜单为每一项等了多久。

### ➕ 添加自己的命令

可以启动程序、脚本或应用，也可以打开链接或文件夹。选择命令适用于哪些文件和位置，需要时放进子菜单。表单会显示程序将收到什么，**试一试**可以在保存之前先运行一次。

不必从零开始：67 个[现成命令](docs/commands.md#ready-made-commands)可以缩小图片、把文件移动到新文件夹、复制不带引号的路径等。还有别人为 Git、7-Zip、Visual Studio Code 等程序制作的[命令集](commands/README.md)，你也可以把自己的命令保存到文件。

现代菜单只有在[开发人员模式](docs/install.md#developer-mode-for-the-modern-menu)下才显示你的命令。

<a href="docs/commands.md"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/commands-dark.webp"><img src="docs/images/commands-light.webp" width="830" alt="命令“Pack with today's date”的表单，以及包含自定义命令的子菜单"></picture></a>

### 🔔 了解程序添加了什么

先看看程序往菜单里加了什么，再决定是否保留。需要的话，时钟旁边的小图标会在有程序添加新菜单项时通知你。

<p align="center">
<a href="docs/menus.md#find-what-makes-the-menu-slow"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/adds-dark.webp"><img src="docs/images/adds-light.webp" width="412" alt="WinRAR 添加的内容：一个包含四个条目的子菜单。菜单为它等待 2 毫秒"></picture></a>
<a href="docs/new-items.md#tell-me-at-once"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/news-dark.webp"><img src="docs/images/news-light.webp" width="412" alt="通知：Git 添加了 6 个菜单项，带有“禁用”和“显示”按钮"></picture></a>
</p>

### ↩️ 改变主意也不要紧

历史记录中的任何更改都可以撤消，顺序不限，几周之后也可以；还能把某项更改连同之后的所有更改一起撤消。[备份](docs/copies.md)更进一步：它把所有菜单保存在一个文件中，显示此后有哪些变化，并可在这台或另一台电脑上还原。

<a href="docs/features.md#undo-copy-and-share"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/history-dark.webp"><img src="docs/images/history-light.webp" width="830" alt="历史记录：已禁用、已删除和已排序的菜单项，每一项都有“撤消”按钮"></picture></a>

### 🧩 还有更多

| 页面 | 可以做什么 |
|---|---|
| **新建** | 禁用或重命名菜单项，添加文件类型，保持你排好的顺序 |
| **发送到**和 **Win+X** | 添加、重命名和禁用快捷方式，恢复 Windows 自带的快捷方式 |
| **打开方式** | 选择 Windows 在任意文件的“打开方式”中列出哪些程序 |
| **文件类型** | 查看只有 `.jpg` 文件、视频、压缩文件或快捷方式的菜单里才有的项目，并可一次为所有类型禁用某个菜单项 |
| **残留项** | 找出早已卸载的程序留下的菜单项，并一次全部删除 |

**想换回旧菜单？** 本应用可以让每次右键单击都[直接打开经典菜单](docs/classic-menu.md)，即使网上常见的注册表方法已经失效也可以。它还能单独禁用 7-Zip、WinRAR 和 Bandizip 子菜单中的条目。完整介绍见[功能](docs/features.md)。

## 🚀 安装

只需要 Windows 11，不需要其他任何东西。从[最新版本](https://github.com/Qyperion/WinContextMenuEditor/releases/latest)下载一个文件：

| 文件 | 什么时候选它 |
|---|---|
| 📦 `WinContextMenuEditor-…-setup.exe` | 拿不准就选它。和其他应用一样安装 |
| 🗜️ `WinContextMenuEditor-…-portable.zip` | 不想安装就选它。解压后运行 `WinContextMenuEditor.exe` |

每种都有两个版本：文件名带 `x64` 的用于 Intel 或 AMD 处理器，带 `arm64` 的用于 ARM 版 Windows。[我的是哪一种？](docs/install.md#what-you-need)

<details>
<summary><b>Windows 提示“Windows 已保护你的电脑”</b></summary>

这些文件没有签名，所以 Windows 不知道是谁制作的。请将文件的校验和与同一版本中的 `SHA256SUMS.txt` 进行比较，然后选择**更多信息**和**仍要运行**。[分步说明](docs/install.md#windows-warns-about-the-file)

</details>

<details>
<summary><b>我的命令没有显示在现代菜单中</b></summary>

没有签名时，Windows 只在开发人员模式下显示它们。本应用会带你找到这个开关。该模式同时也允许安装未签名的应用，所以请先了解[它意味着什么](docs/install.md#developer-mode-for-the-modern-menu)。其他功能都不需要它，包括你在经典菜单中的命令。

</details>

更新和卸载的方法见[安装](docs/install.md)。

## 🔒 放心试用

- **可以撤消。** 禁用菜单项不会删除任何东西。你删除的内容也可以从历史记录中恢复。
- **不要求用不到的权限。** 主程序以普通权限运行。对所有用户生效的更改由一个小型辅助程序完成，Windows 会先征求你的同意，你也会事先看到将写入什么。
- **不影响双击。** 本应用从不更改文件由哪个程序打开。
- **不收集你的数据。** 无需账户，没有遥测。只有检查新版本时才会联网，而且由你决定是否检查。
- **代码全部公开。** 源代码就在这里，每次更改都会运行 5,900 多项测试。

详见[隐私与安全](docs/privacy-and-security.md)。

## 🆚 与其他工具对比

还有其他不错的编辑器，也许其中某一个更适合你。表格中的信息截至 2027 年 1 月。

✅ 支持 · 🟡 部分支持 · ➖ 不支持

| | **WinContext­MenuEditor** | [Context Menu Manager&nbsp;Plus](https://github.com/PLFJY/ContextMenuMgr) | [Context­Menu­Manager](https://github.com/Jack251970/ContextMenuManager) | [Custom Context Menu](https://github.com/ikas-mc/ContextMenuForWindows11) | [Easy Context Menu](https://www.sordum.org/7615/easy-context-menu-v1-6/) |
|---|:---:|:---:|:---:|:---:|:---:|
| 禁用现代菜单中的项目 | ✅ | ✅ | 🟡 少数几个，其余按 ID | ➖ | ➖ |
| 禁用经典菜单中的项目 | ✅ | ✅ | ✅ | ➖ | 🟡 部分位置 |
| 在现代菜单中添加自己的命令 | 🟡 [开发人员模式](docs/install.md#developer-mode-for-the-modern-menu) | ➖ | ➖ | ✅ | ➖ |
| 在经典菜单中添加自己的命令 | ✅ | ✅ | ✅ | ➖ | ✅ |
| “新建”、“发送到”、“打开方式”、Win+X | ✅ | ✅ | ✅ | ➖ | ➖ |
| 只为自己禁用某个菜单项 | ✅ | 🟡 现代菜单 | ➖ | ➖ | ➖ |
| 无需管理员权限 | ✅ | 🟡 安装后 | ➖ | ✅ | 🟡 启动时不需要 |
| 查看单个文件的菜单 | ✅ | 🟡 打开对应的页面 | 🟡 打开对应的页面 | ➖ | ➖ |
| 测出哪些项目拖慢菜单 | ✅ | ➖ | ➖ | ➖ | ➖ |
| 留意新菜单项 | ✅ | 🟡 安装后 | 🟡 登录时 | ➖ | ➖ |
| 事后撤消更改 | ✅ | 🟡 删除的内容 | 🟡 删除的内容 | ➖ | 🟡 它自己的项目 |
| 把所有菜单保存到一个可还原的文件 | ✅ | ➖ | 🟡 启用或禁用的状态 | 🟡 它自己的项目 | 🟡 它自己的项目 |
| 列出已卸载程序的残留 | ✅ | ➖ | 🟡 子菜单中的 | ➖ | ➖ |
| 为所有用户更改 `.exe` 文件和快捷方式的菜单 | ➖ 仅对你生效 | ✅ | ✅ | ➖ | 🟡 `.exe` |
| 任务栏、“开始”菜单和文件资源管理器的开关 | ➖ | ✅ | ✅ | ➖ | 🟡 少数几个 |
| 现成命令 | 67 | 70+ | 约 80 | 22 | 约 50 |
| 语言 | 12 | 3 | 10 | 1，其他语言以文件形式提供 | 34 |
| Windows 10 | ➖ | ✅ | ✅ | ➖ | ✅ |
| 支持 ARM 版 Windows | ✅ | ✅ | ➖ | ✅ | ➖ |
| 获取方式 | 安装程序、zip | winget、安装程序、单文件 | 单文件 | Microsoft Store | zip |
| 许可证 | MIT | GPL-3.0 | GPL-3.0 | LGPL-3.0 | 闭源，免费 |
| 最新版本 | 1.2.0，2027 | 1.9.2，2026 | 4.0.0.9，2026 | 5.9.0.2，2026 | 1.6，2015 |

**以下情况更适合用别的工具：**

- 只想在现代菜单中添加自己的命令：**Custom Context Menu** 正是为此而做。它有签名，来自 Microsoft Store，所以不需要开发人员模式；
- 需要让经典菜单中的新菜单项对这台电脑上的所有人都保持禁用：**Context Menu Manager Plus** 安装后有专门的服务；
- 使用 Windows 10，或者还想要任务栏、“开始”菜单和文件资源管理器的开关：**Context Menu Manager Plus** 或 **ContextMenuManager**（需要 .NET 10）。

<details>
<summary>未列入表格的其他工具</summary>

- [Windows 11 Context Menu Manager](https://github.com/branhill/windows-11-context-menu-manager) 只做一件事，而且很简单：启用和禁用应用添加到现代菜单中的项目。
- [OpenShellMenu](https://github.com/pandaJS404/OpenShellMenu) 是 2026 年 12 月的新工具。它按你电脑上的实际样子画出两种菜单，并可在其中只为你禁用菜单项。它也支持“打开方式”和“新建”，不过“新建”的更改对电脑上的所有人生效。它会保存快照，以便恢复。
- [medallyon 的 ContextMenuManager](https://github.com/medallyon/ContextMenuManager)（不是表格中的那个）显示桌面、文件夹、驱动器和几种文件类型的真实菜单，并可启用和禁用其中的项目。通过 PowerToys 的命令面板也可以，但那需要开发人员模式。
- NirSoft 的 [ShellExView](https://www.nirsoft.net/utils/shexview.html) 和 [ShellMenuView](https://www.nirsoft.net/utils/shell_menu_view.html) 可以列出并禁用各种外壳扩展以及所有文件类型的命令。它们的最后版本是 2019 年的。
- [Nilesoft Shell](https://github.com/moudey/Shell) 走的是另一条路：用它自己的菜单取代 Windows 的菜单，并通过文本文件配置。

</details>

哪一行有误或者过时了？请[告诉我](https://github.com/Qyperion/WinContextMenuEditor/issues)，我会改正。

## ❓ 常见问题

<details>
<summary><b>程序更新后，我的更改还在吗？</b></summary>

大多数情况下还在。本应用在你的账户中记下某个菜单项已禁用，而不改动程序自己的注册信息，所以多数程序更新不会让它重新出现。如果真的出现了，本应用会通知你，点一下即可再次禁用，也可以[自动禁用](docs/new-items.md#turn-items-off-automatically)。

</details>

<details>
<summary><b>哪些菜单项不能禁用？</b></summary>

剪切、复制、重命名、删除等：它们由 Windows 自己放进每个菜单。图片的子菜单 **AI 操作**也是这样。本应用会列出它，并打开 Windows 的相应页面，你可以在那里关闭它提供的内容。

</details>

<details>
<summary><b>Windows 现在有自己的设置页面了，为什么还要用这个应用？</b></summary>

一些较新的 Windows 版本有**设置 › 个性化 › 上下文菜单**。那个页面只涉及现代菜单。在 Windows 允许的情况下，本应用提供同样的开关，此外还能管理经典菜单、“新建”、“发送到”和你自己的命令，并且可以撤消更改。

</details>

<details>
<summary><b>它需要一直运行吗？</b></summary>

不需要。关闭它之后，菜单会保持你设置的样子。只有通知新菜单项的图标会继续运行，前提是你启用了它。

</details>

<details>
<summary><b>卸载后，我的命令会怎样？</b></summary>

由你决定。经典菜单中的命令可以保留，没有本应用也能继续使用。现代菜单中的命令会等到本应用重新安装后再出现。[哪些会保留，哪些会删除](docs/install.md#uninstall)

</details>

## 🌍 语言

英语、简体中文、法语、德语、意大利语、日语、波兰语、葡萄牙语（巴西）、俄语、西班牙语、土耳其语和乌克兰语。本应用使用 Windows 的语言，也可以自己选择。

大多数译文，包括本页，还没有经过母语者校对。发现了别扭的说法？欢迎[改正](CONTRIBUTING.md#correct-a-word)：每种语言的文本都在一个文件里。

## 📚 文档

文档目前只有英文版。

| 页面 | 内容 |
|---|---|
| [功能](docs/features.md) | 本应用能做的一切，以及它不做的事 |
| [安装](docs/install.md) | 选择哪个文件、开发人员模式、更新、卸载 |
| [自己的命令](docs/commands.md) | 试运行、参数、子菜单、现代菜单与经典菜单、限制 |
| [命令集](commands/README.md) | 别人制作的现成命令，以及如何提交你的命令 |
| [各种菜单](docs/menus.md) | 单个文件、变慢的原因、文件类型、“新建”、“发送到”、Win+X、“打开方式”，以及只对你或对所有用户生效 |
| [新菜单项](docs/new-items.md) | 本应用如何发现程序添加的内容，以及如何禁用它们 |
| [备份](docs/copies.md) | 把所有菜单保存在一个文件中 |
| [经典菜单](docs/classic-menu.md) | 如何让它先打开，以及旧的注册表方法为什么失效 |
| [隐私与安全](docs/privacy-and-security.md) | 网络、管理员权限、哪些内容保存在哪里 |
| [更新日志](CHANGELOG.md) | 有哪些新内容 |

## 🛠️ 自行构建

```powershell
git clone https://github.com/Qyperion/WinContextMenuEditor.git
cd WinContextMenuEditor
dotnet run --project src/Desktop
```

需要 .NET 11 SDK。本应用用 C# 和 WinUI 3 编写，并提前编译为本机代码。测试、翻译和发布见[参与贡献](CONTRIBUTING.md)，报告安全问题的方法见[安全](SECURITY.md)。

## 📄 许可证

[MIT](LICENSE)。发布的文件中还包含他人的成果，全部列在 [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) 中。图片中其他程序的名称和图标归其所有者所有。
