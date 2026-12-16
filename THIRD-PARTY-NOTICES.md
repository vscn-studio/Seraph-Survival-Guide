# 第三方版权与许可声明

本文件记录本仓库源码、构建和测试中可确认的第三方组件。Seraph Survival Guide 自有代码、文档和配置采用仓库根目录 `LICENSE` 中的 MIT License，第三方组件仍受各自权利人和许可约束。

## 发布包内容范围

检查 `dist/seraphguide-1.0.0.zip` 与 `dist/seraphguidepackage-1.0.0.zip` 后，包内分别只有本项目的 DLL、模组清单和 JSON 配置。没有随包复制第三方 DLL、第三方贴图、模型、音频或游戏资产。

可视化场景在运行时从 Vintage Story 和已安装模组读取注册的物品、方块及玩家模型。教学配置含有外部模组 ID、手册页和配方编号作为兼容映射。这些引用不代表本项目拥有或重新分发对应模组内容。

## 模组源码的第三方依赖

以下版本由当前 Vintage Story 1.22.7 开发环境中的程序集版本确认。项目使用 `Private="false"` 引用这些游戏目录程序集，不会将它们复制进本项目的发布 ZIP。

| 组件 | 版本 | 版权归属 | 许可与来源 |
| --- | --- | --- | --- |
| Harmony (`0Harmony`) | 2.4.2.0 | Copyright © 2017 Andreas Pardeike | MIT License，<https://github.com/pardeike/Harmony> |
| protobuf-net | 2.4.9.1 | Marc Gravell | Apache License 2.0，<https://github.com/protobuf-net/protobuf-net> |
| OpenTK.Graphics、OpenTK.Mathematics | 4.9.4.0 | Copyright © 2006–2018 Stefanos Apostolopoulos，Open Toolkit contributors | MIT License，<https://github.com/opentk/opentk> |
| Newtonsoft.Json | 13.0.4 | Copyright © James Newton-King 2008 | MIT License，<https://github.com/JamesNK/Newtonsoft.Json> |
| cairo-sharp / Cairo Graphics | cairo-sharp 程序集版本 1.0.0.0 | Vintage Story 发行包的 `credits.txt` 将 Cairo Graphics 列为开源库 | 当前游戏发行目录未提供可对应到此 `cairo-sharp.dll` 版本的独立许可证文件。本项目不分发该程序集；请以 Vintage Story 官方发行附带的许可资料及上游 Cairo / GtkSharp 声明为准。 |

## Vintage Story 程序集与游戏内容

项目为 Vintage Story 1.22.7 编译，并引用 `VintagestoryAPI`、`VintagestoryLib`、`VSEssentials` 和 `VSSurvivalMod`。这些由 Vintage Story 官方发行提供，版权与再分发条件由 Anego Studios 及相关权利人决定，受 Vintage Story 的发行条款约束。本仓库及模组 ZIP 不包含这些程序集。

Vintage Story 自带的 `credits.txt` 列有游戏所使用的其他开源库、音频、贴图和模型权利信息。本项目没有复制该文件所列游戏资产。运行时在玩家已安装游戏中读取模型，不会把模型嵌入教程包。

## 测试专用及传递依赖

下列组件出现在测试工程或其传递依赖中，不进入两个模组 ZIP：

| 组件 | 版本 | 版权归属 | 许可与来源 |
| --- | --- | --- | --- |
| SkiaSharp | 3.119.0.0 | Microsoft Corporation 及 SkiaSharp contributors | MIT License，<https://github.com/mono/SkiaSharp> |
| Mono.Cecil | 0.11.6.0 | Copyright © 2008–2018 Jb Evain | MIT License，<https://github.com/jbevain/cecil> |
| MonoMod.Utils、MonoMod.Core、MonoMod.ILHelpers、MonoMod.Backports | 测试依赖图所示版本 | MonoMod contributors；相关程序集标注 0x0ade、DaNike | MIT License，<https://github.com/MonoMod/MonoMod> |
| MonoMod.Iced / iced | 1.21.0.0 | Copyright © 2018–present iced project and contributors | MIT License，<https://github.com/icedland/iced> |
| System.ServiceModel.Primitives、System.Private.ServiceModel | 4.5.0.3 | Microsoft Corporation | MIT License，<https://github.com/dotnet/wcf> |

## 许可文本

第三方组件的完整许可文本请参阅上表所列上游仓库或随 Vintage Story 官方发行提供的许可文件。本项目只在发布包未包含相关组件的范围内记录依赖和版权，不授予第三方代码、游戏内容或其他模组资产的额外权利。
