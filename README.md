# HoYoStudio

Windows 上的米哈游 Unity 资源浏览与导出工具。打开原神 BLK 或崩坏：星穹铁道 BLOCK 文件，就能在主窗口浏览资源名称、容器路径和类型，点选后读取对应资源进行预览。本版由 **MoYiJiangNan** 基于 AnimeStudio 开发。[作者主页](https://github.com/Dongyifengs) · [上游项目](https://github.com/Escartem/AnimeStudio)

[下载与运行](#下载与运行) · [批量浏览](#批量浏览) · [性能对比](#性能对比) · [源码构建](#building)

## 下载与运行

在最新成功的 Build 工作流中下载 Windows x64 压缩包，安装与包版本对应的 .NET Desktop Runtime。解压后运行 `HoYoStudio.exe`，命令行入口为 `HoYoStudio.CLI.exe`。[构建产物](https://github.com/Dongyifengs/HoYoStudio/actions/workflows/build.yml) · [.NET 桌面运行时](https://dotnet.microsoft.com/download/dotnet)

## 批量浏览

1. 在「关于」旁选择游戏和版本，然后加载文件、文件夹或直接拖入文件。
2. 普通导入完成后，全部结果直接显示在主窗口。名称索引存放在磁盘，大批文件分批扫描。缓存位置可在「选项 → 临时文件夹」中更改。
3. 需要只看特定类型时，选择「仅扫描资源列表」，勾选需要的类型，点击「加载勾选类型」。搜索支持资源名称和容器路径。

命令行导出原神纹理和精灵图的示例：

```powershell
.\HoYoStudio.CLI.exe .\input .\output --game GI --types Texture2D,Sprite --export_type convert
```

## 性能对比

### 低内存下加载 100–200 个大文件

从原神安装目录取真实 BLK，选择「原神 → 正式版」。两版对每组使用完全相同的输入和顺序，各运行一次，托管堆上限均为 **768 MiB**。下表统计从提交文件到主窗口可浏览资源列表的时间；内存为整个进程的峰值工作集。

| 输入 | AnimeStudio 原版（76234e9） | HoYoStudio 1.1.0 |
| --- | --- | --- |
| 最大的 100 个文件，合计 5.04 GiB | 第 1 个文件解压时报内存不足，未完成 | **39.6 秒**，340.3 MiB，列出 843,126 项 |
| 小于 50 MiB 的文件中最大的 200 个，合计 9.74 GiB | 第 4 个文件解压时报内存不足，未完成 | **47.9 秒**，183.9 MiB，列出 609,507 项 |

100 文件组的最大单文件约 132.7 MiB；200 文件组每个约 49.6–50.0 MiB。两组独立取样，200 文件组排除了最大的包。原版在确认内存提示后继续加载，两次首次异常都发生在 `Blb3File.ReadFiles` 为解压后的条目分配 `MemoryStream` 时。测试监测到 `OutOfMemoryException` 后终止该进程，因此没有原版的完成耗时。这个结果适用于上述内存限制，无法据此推断不限内存时的表现或 Windows 蓝屏原因。

HoYoStudio 分批建立磁盘索引，看到列表后才按需读取选中的资源。以上数字衡量列表可用性，完整预览、导出的成本另计。

### 启动与 10 文件对照

在同一台电脑上分别用上游 AnimeStudio 和 HoYoStudio 打开相同的原神文件。混合样本中，两边都列出 237 项资源，HoYoStudio 的峰值工作集减少约 **56%**。小文件组也节省了内存，但建立磁盘索引使列表显示稍慢。

| 指标（4 次中位数） | AnimeStudio 原版 | HoYoStudio 1.1.0 |
| --- | ---: | ---: |
| 启动至主窗口出现 | 359.5 ms | 369.5 ms |
| 主窗口空闲工作集 | 81.5 MiB | 81.7 MiB |
| 10 个小文件 · 列出 160 项 | 118 ms | 159 ms |
| 同组进程峰值工作集 | 118.7 MiB | 101.6 MiB |
| 10 个混合大小文件 · 列出 237 项 | 322.5 ms | 313 ms |
| 同组进程峰值工作集 | 232.3 MiB | 101.3 MiB |

<details>
<summary>测试环境、输入文件与计时口径</summary>

- Windows 11 企业版（26300），Core i7-12700，约 16 GB 内存。.NET 9 Windows x64 Release。上游基线为本版分叉点 [76234e9](https://github.com/Escartem/AnimeStudio/commit/76234e9f6f5a839504f41f9612719529fe2309a5)。
- 每组按「原版、修改版、修改版、原版」顺序运行两轮。每次新起进程，保留 Windows 文件缓存。启动测试运行实际 EXE，从创建进程计到检测到有标题的主窗口，约 600 ms 后采样空闲工作集。
- 加载测试用同一 WinForms 测试程序分别调用两个版本的 GUI 导入入口，选择原神正式版，从提交文件计到资源列表有可浏览的行，两边使用相同的 768 MiB 托管堆上限。峰值取 Windows 记录的整个测试进程工作集，包括 GUI 和原生库。
- 原版在列出资源前读取对象；HoYoStudio 先构建磁盘索引，点选后再读取对象。因此表中耗时描述的是**看到资源列表需要多久**。首次预览和导出耗时另计。
- 小文件组合计 13,147,563 字节。文件名（省略 `.blk`）为 `21617934`、`22710396`、`22945544`、`25002195`、`26604097`、`20090064`、`20373217`、`20582324`、`21173562`、`21546952`。混合组保留前八个，最后两个换为 `00499240`、`16131977`，合计 52,502,664 字节。

</details>

# Building

You need Visual Studio 2022 with the C++ desktop workload and the .NET 9 and 10 SDKs.

`build.ps1` builds the GUI and the CLI for both frameworks and packages them into `dist`. That's the same script the CI runs, so if it works there it works locally. For day to day work `dotnet build AnimeStudio.GUI` is enough, the packaging step is only needed for a release.

The native libraries are not built by that script, they sit prebuilt in `AnimeStudio.Libraries` and only need rebuilding when you touch their sources. Each one is its own project in the solution and outputs straight into that folder :

| Project | Output | What it does |
| --- | --- | --- |
| `AnimeStudio.Ooz` | `AnimeStudio.Ooz.dll` | Kraken / Mermaid / Leviathan decompression |
| `AnimeStudio.FBXNative` | `AnimeStudio.FBXNative.dll` | FBX export, needs the Autodesk FBX SDK at exactly version 2020.3.7 installed |
| `AnimeStudio.HLSLDecompiler` | `AnimeStudio.HLSLDecompiler.dll` | Shader decompilation |
| `AnimeStudio.ACL.DB` / `.ZZZ` / `.SR` | `AnimeStudio.ACL.*.dll` | Animation decompression, one per ACL version |

They are all x64 only and excluded from the solution build, build them by hand when needed.

Contributions are welcome, whether it's a new game, a fix for an existing one or anything else. Open a PR and it'll get looked at.

---

# Contributors ✨

Thanks goes to these wonderful people :

<!-- ALL-CONTRIBUTORS-LIST:START - Do not remove or modify this section -->
<!-- prettier-ignore-start -->
<!-- markdownlint-disable -->
<table>
  <tbody>
    <tr>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/hrothgar234567"><img src="https://avatars.githubusercontent.com/u/215089974?v=4?s=100" width="100px;" alt="hrothgar234567"/><br /><sub><b>hrothgar234567</b></sub></a><br /><a href="https://github.com/Escartem/AnimeStudio/commits?author=hrothgar234567" title="Code">💻</a> <a href="https://github.com/Escartem/AnimeStudio/pulls?q=is%3Apr+reviewed-by%3Ahrothgar234567" title="Reviewed Pull Requests">👀</a> <a href="#ideas-hrothgar234567" title="Ideas, Planning, & Feedback">🤔</a> <a href="#question-hrothgar234567" title="Answering Questions">💬</a> <a href="#platform-hrothgar234567" title="Packaging/porting to new platform">📦</a> <a href="#security-hrothgar234567" title="Security">🛡️</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://soundcloud.com/eleiyas/"><img src="https://avatars.githubusercontent.com/u/16349939?v=4?s=100" width="100px;" alt="Elliot Bastiani"/><br /><sub><b>Elliot Bastiani</b></sub></a><br /><a href="https://github.com/Escartem/AnimeStudio/commits?author=Eleiyas" title="Code">💻</a> <a href="#ideas-Eleiyas" title="Ideas, Planning, & Feedback">🤔</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/yarik0chka"><img src="https://avatars.githubusercontent.com/u/64433879?v=4?s=100" width="100px;" alt="yarik0chka"/><br /><sub><b>yarik0chka</b></sub></a><br /><a href="https://github.com/Escartem/AnimeStudio/commits?author=yarik0chka" title="Code">💻</a> <a href="https://github.com/Escartem/AnimeStudio/issues?q=author%3Ayarik0chka" title="Bug reports">🐛</a> <a href="#question-yarik0chka" title="Answering Questions">💬</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://www.youtube.com/c/Manashiku"><img src="https://avatars.githubusercontent.com/u/46613923?v=4?s=100" width="100px;" alt="manashiku"/><br /><sub><b>manashiku</b></sub></a><br /><a href="https://github.com/Escartem/AnimeStudio/commits?author=Manashiku" title="Code">💻</a> <a href="https://github.com/Escartem/AnimeStudio/issues?q=author%3AManashiku" title="Bug reports">🐛</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/Razmoth"><img src="https://avatars.githubusercontent.com/u/32140579?v=4?s=100" width="100px;" alt="Razmoth"/><br /><sub><b>Razmoth</b></sub></a><br /><a href="https://github.com/Escartem/AnimeStudio/commits?author=Razmoth" title="Code">💻</a> <a href="https://github.com/Escartem/AnimeStudio/issues?q=author%3ARazmoth" title="Bug reports">🐛</a> <a href="#ideas-Razmoth" title="Ideas, Planning, & Feedback">🤔</a> <a href="#research-Razmoth" title="Research">🔬</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/Dimbreath"><img src="https://avatars.githubusercontent.com/u/1474840?v=4?s=100" width="100px;" alt="Dimbreath"/><br /><sub><b>Dimbreath</b></sub></a><br /><a href="https://github.com/Escartem/AnimeStudio/issues?q=author%3ADimbreath" title="Bug reports">🐛</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/LukeFZ"><img src="https://avatars.githubusercontent.com/u/17146677?v=4?s=100" width="100px;" alt="Luke"/><br /><sub><b>Luke</b></sub></a><br /><a href="https://github.com/Escartem/AnimeStudio/issues?q=author%3ALukeFZ" title="Bug reports">🐛</a> <a href="#security-LukeFZ" title="Security">🛡️</a></td>
    </tr>
    <tr>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/aelurum"><img src="https://avatars.githubusercontent.com/u/6244109?v=4?s=100" width="100px;" alt="VaDiM"/><br /><sub><b>VaDiM</b></sub></a><br /><a href="https://github.com/Escartem/AnimeStudio/commits?author=aelurum" title="Code">💻</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://festivity.moe/"><img src="https://avatars.githubusercontent.com/u/77230051?v=4?s=100" width="100px;" alt="festivity"/><br /><sub><b>festivity</b></sub></a><br /><a href="https://github.com/Escartem/AnimeStudio/commits?author=festivities" title="Code">💻</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/MiemieMethod"><img src="https://avatars.githubusercontent.com/u/40489495?v=4?s=100" width="100px;" alt="方法放寒假"/><br /><sub><b>方法放寒假</b></sub></a><br /><a href="https://github.com/Escartem/AnimeStudio/commits?author=MiemieMethod" title="Code">💻</a> <a href="#platform-MiemieMethod" title="Packaging/porting to new platform">📦</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/jokelbaf"><img src="https://avatars.githubusercontent.com/u/60827680?v=4?s=100" width="100px;" alt="JokelBaf"/><br /><sub><b>JokelBaf</b></sub></a><br /><a href="https://github.com/Escartem/AnimeStudio/commits?author=jokelbaf" title="Code">💻</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/formagGinoo"><img src="https://avatars.githubusercontent.com/u/67542068?v=4?s=100" width="100px;" alt="formagGino"/><br /><sub><b>formagGino</b></sub></a><br /><a href="https://github.com/Escartem/AnimeStudio/commits?author=formagGinoo" title="Code">💻</a> <a href="#platform-formagGinoo" title="Packaging/porting to new platform">📦</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/hashblen"><img src="https://avatars.githubusercontent.com/u/62646051?v=4?s=100" width="100px;" alt="Hashblen"/><br /><sub><b>Hashblen</b></sub></a><br /><a href="https://github.com/Escartem/AnimeStudio/issues?q=author%3Ahashblen" title="Bug reports">🐛</a> <a href="https://github.com/Escartem/AnimeStudio/commits?author=hashblen" title="Code">💻</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/Sieluna"><img src="https://avatars.githubusercontent.com/u/88884784?v=4?s=100" width="100px;" alt="Sieluna"/><br /><sub><b>Sieluna</b></sub></a><br /><a href="https://github.com/Escartem/AnimeStudio/commits?author=Sieluna" title="Code">💻</a> <a href="#infra-Sieluna" title="Infrastructure (Hosting, Build-Tools, etc)">🚇</a></td>
    </tr>
    <tr>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/1004452714"><img src="https://avatars.githubusercontent.com/u/28773469?v=4?s=100" width="100px;" alt="DarkFlameMaster"/><br /><sub><b>DarkFlameMaster</b></sub></a><br /><a href="https://github.com/Escartem/AnimeStudio/issues?q=author%3A1004452714" title="Bug reports">🐛</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/SherkeyXD"><img src="https://avatars.githubusercontent.com/u/57581480?v=4?s=100" width="100px;" alt="SherkeyXD"/><br /><sub><b>SherkeyXD</b></sub></a><br /><a href="https://github.com/Escartem/AnimeStudio/commits?author=SherkeyXD" title="Code">💻</a> <a href="https://github.com/Escartem/AnimeStudio/issues?q=author%3ASherkeyXD" title="Bug reports">🐛</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/djpadbit"><img src="https://avatars.githubusercontent.com/u/9431263?v=4?s=100" width="100px;" alt="djpadbit"/><br /><sub><b>djpadbit</b></sub></a><br /><a href="https://github.com/Escartem/AnimeStudio/commits?author=djpadbit" title="Code">💻</a> <a href="#platform-djpadbit" title="Packaging/porting to new platform">📦</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/tserj"><img src="https://avatars.githubusercontent.com/u/17748861?v=4?s=100" width="100px;" alt="tserj"/><br /><sub><b>tserj</b></sub></a><br /><a href="https://github.com/Escartem/AnimeStudio/issues?q=author%3Atserj" title="Bug reports">🐛</a></td>
      <td align="center" valign="top" width="14.28%"><a href="http://momokko.moe"><img src="https://avatars.githubusercontent.com/u/78632509?v=4?s=100" width="100px;" alt="綾瀬桃桃"/><br /><sub><b>綾瀬桃桃</b></sub></a><br /><a href="https://github.com/Escartem/AnimeStudio/issues?q=author%3AMomoko-Ayase" title="Bug reports">🐛</a> <a href="https://github.com/Escartem/AnimeStudio/commits?author=Momoko-Ayase" title="Code">💻</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/bbdd2729"><img src="https://avatars.githubusercontent.com/u/179790579?v=4?s=100" width="100px;" alt="bbdd"/><br /><sub><b>bbdd</b></sub></a><br /><a href="https://github.com/Escartem/AnimeStudio/commits?author=bbdd2729" title="Code">💻</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/ihzgniqgnem"><img src="https://avatars.githubusercontent.com/u/161725897?v=4?s=100" width="100px;" alt="ihzgniqgnem"/><br /><sub><b>ihzgniqgnem</b></sub></a><br /><a href="https://github.com/Escartem/AnimeStudio/issues?q=author%3Aihzgniqgnem" title="Bug reports">🐛</a> <a href="https://github.com/Escartem/AnimeStudio/commits?author=ihzgniqgnem" title="Code">💻</a></td>
    </tr>
    <tr>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/Koko-boya"><img src="https://avatars.githubusercontent.com/u/53186299?v=4?s=100" width="100px;" alt="Koks"/><br /><sub><b>Koks</b></sub></a><br /><a href="https://github.com/Escartem/AnimeStudio/commits?author=Koko-boya" title="Code">💻</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/xiaoding521234"><img src="https://avatars.githubusercontent.com/u/167662303?v=4?s=100" width="100px;" alt="xiaoding521234"/><br /><sub><b>xiaoding521234</b></sub></a><br /><a href="https://github.com/Escartem/AnimeStudio/commits?author=xiaoding521234" title="Code">💻</a> <a href="https://github.com/Escartem/AnimeStudio/issues?q=author%3Axiaoding521234" title="Bug reports">🐛</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/Melioli"><img src="https://avatars.githubusercontent.com/u/31974197?v=4?s=100" width="100px;" alt="Meliodas"/><br /><sub><b>Meliodas</b></sub></a><br /><a href="https://github.com/Escartem/AnimeStudio/issues?q=author%3AMelioli" title="Bug reports">🐛</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/YinCQL"><img src="https://avatars.githubusercontent.com/u/71113782?v=4?s=100" width="100px;" alt="YinCQL"/><br /><sub><b>YinCQL</b></sub></a><br /><a href="https://github.com/Escartem/AnimeStudio/issues?q=author%3AYinCQL" title="Bug reports">🐛</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/Hellyon"><img src="https://avatars.githubusercontent.com/u/33961650?v=4?s=100" width="100px;" alt="Ilyace Benjelloun"/><br /><sub><b>Ilyace Benjelloun</b></sub></a><br /><a href="https://github.com/Escartem/AnimeStudio/issues?q=author%3AHellyon" title="Bug reports">🐛</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/Dongyifengs"><img src="https://avatars.githubusercontent.com/u/62745541?v=4&amp;s=100" width="100px;" alt="MoYiJiangNan"/><br /><sub><b>MoYiJiangNan</b></sub></a><br />HoYoStudio 修改版作者</td>
    </tr>
  </tbody>
</table>

<!-- markdownlint-restore -->
<!-- prettier-ignore-end -->

<!-- ALL-CONTRIBUTORS-LIST:END -->

Contributions of any kind welcome!

---

# Credits

Anime Studio is a fork of [Studio](https://github.com/RazTools/Studio) by Razmoth, itself a fork of [AssetStudio](https://github.com/Perfare/AssetStudio) by Perfare. After Razmoth's repo was discontinued things started breaking as games evolved, and several forks appeared fixing different bits without ever merging back into each other. This one aims at being the place where those fixes live together. Most of what's here started in those two projects.

The native side is built on other people's work :

- [ooz](https://github.com/powzix/ooz) by powzix, through [zao's fork](https://github.com/zao/ooz) - Kraken decompression
- [FBX SDK](https://aps.autodesk.com/developer/overview/fbx-sdk) by Autodesk, wrapper based on Perfare's and hozuki's - FBX export
- [3Dmigoto](https://github.com/bo3b/3Dmigoto) and [HLSLcc](https://github.com/Unity-Technologies/HLSLcc) by Unity - shader decompilation
- [ACL](https://github.com/nfrechette/acl) and [RTM](https://github.com/nfrechette/rtm) by Nicholas Frechette, wrappers by Razmoth - animation decompression
- [FMOD Engine](https://www.fmod.com/) by Firelight Technologies - audio preview and export

FMOD is used under Firelight's free license for non commercial use, and the FBX SDK under Autodesk's terms. Everything else is MIT or similar, see each project for details.