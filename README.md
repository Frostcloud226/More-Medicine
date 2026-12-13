<div align="center">

# More Medicine

一个很无聊的《Casualties Unknown》医疗模组。

[![License](https://img.shields.io/badge/license-MIT-blue.svg?style=flat-square)](LICENSE)
[![Version](https://img.shields.io/badge/version-v1.1.0-brightgreen.svg?style=flat-square)](#)
[![powered by DeepSeek](https://img.shields.io/badge/powered_by-DeepSeek-4D6BFE?style=flat-square&logo=deepseek&logoColor=white)](https://www.deepseek.com)
[![powered by Xiaomi Mimo](https://img.shields.io/badge/powered_by-Xiaomi_MiMo-404040?style=flat-square&logo=xiaomi&logoColor=white)](https://mimo.mi.com)

</div>

## 简介

为《Casualties Unknown》加入一系列额外的医疗药品，或许是好用，或许是搞怪，谁知道呢（）

拥有 预灌装小药瓶系列、预装注射器系列、注射笔系列、口服药系列、和医疗器械系列、急救耗材系列

拥有100+新物品（其实大部分都是原版药液的预灌装），5+ 新药物和药液

你甚至可以在未知伤亡上掰安瓿awa(?)

**物品效果、获取方式与合成配方见 [`docs/`](docs/)**。

## 环境要求

| 项目 | 要求 |
| --- | --- |
| 游戏 | Casualties Unknown |
| 模组框架 | [BepInEx 5.4](https://builds.bepinex.dev/)（已装好并能正常启动游戏） |
| 构建 | .NET SDK 6.0+（工程目标 `netstandard2.1`） |
| 参考程序集 | 游戏本体目录（`CasualtiesUnknown_Data/Managed`）与 `BepInEx/core` |

## 构建

构建需要通过 `GameDir` 告诉工程游戏根目录（即包含 `CasualtiesUnknown_Data` 与 `BepInEx` 的那一层）：

```powershell
# 方式一：命令行参数
dotnet build -p:GameDir="D:\Games\CasualtiesUnknown"

# 方式二：环境变量
$env:GameDir = "D:\Games\CasualtiesUnknown"
dotnet build
```

未设置 `GameDir` 时构建会直接报错并提示，不会瞎猜路径。

产物位置：

```
bin/Debug/netstandard2.1/more_medicine.dll
```

### 关于 `warning NU1900`（可忽略，工程里已规避）

偶尔会看到：

```
warning NU1900: 获取包漏洞数据时出错: Read-only file system :
'/home/<user>/.local/share/NuGet/http-cache/.../vuln_index.dat-new'
```

这是 NuGet 的漏洞审计功能在每次 restore 时都要刷新漏洞库、却写不进 `HOME` 下的
http-cache 导致的（只读 HOME、容器或沙箱环境常见）。本工程不引用任何 NuGet 包，
审计没有意义，所以 `more-medicine.csproj` 里已设置 `NuGetAudit=false`。
若以后引入 NuGet 包并希望恢复扫描，用 `dotnet build -p:NuGetAudit=true` 覆盖即可；
也可以在构建前把缓存挪到可写目录：

```bash
NUGET_HTTP_CACHE_PATH="$PWD/.nuget-http-cache" dotnet build
```

## 安装

1. 确认游戏已安装 BepInEx，且能正常进游戏。
2. 把 `more_medicine.dll` 放到：

   ```
   <游戏根目录>/BepInEx/plugins/more_medicine.dll
   ```

3. 启动游戏，可在 BepInEx 日志中看到 `more_medicine` 加载与补丁自检信息。

升级时直接覆盖同名 DLL 即可；卸载则删掉该文件。

开发时建议用软链接代替复制，这样 `dotnet build` 覆盖产物后不必再手动粘贴：

```bash
ln -sf "<仓库>/bin/Debug/netstandard2.1/more_medicine.dll" \
       "<游戏根目录>/BepInEx/plugins/more_medicine.dll"
```

注意软链接指向的是 `bin/Debug/`；改用 `-c Release` 构建时要把链接重指到 `bin/Release/netstandard2.1/`。
游戏只在启动时加载插件，替换 DLL 后需要重启游戏。

## 注意事项

- **依赖 BepInEx**：没有 BepInEx 的环境跑不起来；本模组通过 Harmony 打补丁，只扫描自身程序集，正常情况下不会干扰其它 mod。
- **物品语言**：模组会在 `Locale.LoadLanguage` 时注入自己的词条（中/英随游戏语言），无需手动改游戏的 `Lang/*.json`。
- **与其它改物品表的 mod 共存**：本模组通过统一注册入口挂载自定义物品，理论上可共存；若别的 mod 整体替换了 `Item.SetupItems()` 之类入口，仍可能冲突——出问题先看 BepInEx 日志。
- **游戏版本更新**：游戏大版本更新后内部方法可能变化，导致补丁失效或报错；此时请先更新 BepInEx，再对照日志确认本模组是否仍兼容。
- **开发用**：新增物品时把注册挂在 `src/Plugin.cs` 即可，补丁与生命周期由 `src/Core/ItemRegistrar` 统一驱动；具体物品文档写在 `docs/新药物/` 等目录。

## 文档

| 目录 | 内容 |
| --- | --- |
| [`docs/新药物/`](docs/新药物/) | 已实装物品的详细介绍（效果、获取、合成） |
| [`docs/新效果/`](docs/新效果/) | 效果向设计 |


## AI参与说明
本仓库有DeepSeek和Xiaomi MiMo参与

## 开源协议
本仓库使用 [MIT](LICENSE) 开源协议