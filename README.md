# Seraph Survival Guide

适用于 Vintage Story 1.22.7 的新手引导与实操教程模组，作者 HansJack。项目由底层功能模组和教学内容模组组成，两个模组版本均为 `1.0.6`，均为双端模组。

## 安装

| 安装包 | 模组 ID | 用途 |
| --- | --- | --- |
| `seraphguide-1.0.6.zip` | `seraphguide` | 新手教程接入、服务端新手保护和手册教程入口。 |
| `seraphguidepackage-1.0.6.zip` | `seraphguidepackage` | 整合包章节和可监测的实操教程，依赖 `seraphguide` 1.0.6。 |

单独安装底层模组时使用原版新手流程。使用本项目的整合包教学时，客户端和服务端都需要安装两个 ZIP。更新时替换旧版本并重启游戏或服务器。若从旧版 `vsssgmod` 迁移，请先移除旧 ZIP，避免重复加载。

底层模组依赖游戏和生存模组 `1.22.7`，教学包依赖 `seraphguide` `1.0.6`。

## 兼容模组

教学包按模组 ID 识别兼容内容。安装对应模组后，相关章节、手册页和教程目标会自动启用。未安装的模组不会显示对应内容。下表覆盖整合包配置中的全部兼容项，模组显示名称可能随版本变化。

| 章节 | 兼容模组 ID |
| --- | --- |
| `quickstart` | `seraphguidepackage` |
| `controls` | `betterhandbook`, `betterentityinteraction`, `precisepickedup`, `extrainfo`, `pinyinsearch`, `betterchinese`, `chineselinebreak`, `fontsettings`, `vscnlangpack`, `vscnlangpackupdater`, `unbindhotkeys`, `hudclockpatch` |
| `tools` | `toolsmith`, `toolsmithweapons` |
| `craft` | `rkncrafting`, `grasstoropes`, `duncansgrass` |
| `water` | `vsslssmod`, `realisticwater`, `tankardsandgoblets` |
| `logging` | `loggingmod` |
| `fire` | `realsmoke`, `realsmokeqppatch`, `candela`, `torchesheat`, `clickuptorches`, `oillampsanywhere`, `pyrogenesiscontinued`, `smokescent`, `rkncrafting`, `vsslssmod`, `portcullis` |
| `climate` | `betterandimprovedweather2`, `dynamicseasonaltemperature`, `condensation`, `comfybeds`, `seasonalflowers` |
| `care` | `downed`, `dead`, `progressivebleeding` |
| `clean` | `soapandlyecontinued` |
| `food` | `foragersgamble`, `primitivesurvival`, `stickroast`, `rusticcookery`, `stonebakeoven`, `slowtox`, `herbalinfusions` |
| `storage` | `foodshelves`, `purposefulstorage`, `storagetweaks`, `offlinenospoil`, `longtermfood`, `ovensmoking`, `fieldsofsalt`, `rusticcookery`, `cottageindustry` |
| `farm` | `chinesefarming`, `farmingrevamped`, `invfarming`, `wildfarmingfork`, `naturalfertilizer`, `ashes` |
| `animals` | `catchlivestock`, `flocks`, `genelib`, `butchering`, `butcheringseraphlevelingcompatibility`, `hideracks`, `bloodtrail` |
| `cloth` | `spinningwheel` |
| `mining` | `visibleoresandminerals`, `stonepickaxe`, `stonequarryrepckfipil`, `em`, `smithingplusplus`, `betternails`, `seraphleveling`, `classesremoved` |
| `build` | `vscngroundworks`, `desirepaths`, `fastpackeddirtpaths`, `easybuilding`, `scaffolding`, `vsroofing`, `chiseltools`, `cbr`, `chiseledwallmounting`, `freeplace`, `kevinsfurniture`, `survivalcomplements` |
| `clay` | `bricklayers`, `brickyard`, `glazedpots` |
| `industry` | `thetruearchimedesscrew`, `realisticrapids`, `tandemwaterwheelfix`, `cottageindustry` |
| `map` | `algernonsterrainsampler`, `watersheds`, `terraprety`, `immersivemaps`, `chinesecompass`, `spyglassfork`, `creaturefootsteps`, `footprints`, `opttageia`, `crawlanddive` |
| `haul` | `carryon`, `carryonlib`, `cartcarryonpatch`, `cartwrightscaravan`, `equusferus`, `jaunt`, `mountlogoutguard`, `shipwright`, `walkableentities`, `ziplines`, `mineshaftelevator` |
| `village` | `vsscsmod`, `vsscpmod`, `simplevoicechat`, `vsmechanicallocks`, `portcullis`, `vsrestraints`, `tranqarrows` |
| `trade` | `vinconomy`, `commercially`, `coinage`, `billposting`, `envelopes` |
| `arts` | `vintagecanvas`, `vsinstrumentsredux`, `vsinstrumentsreduxexpansionc`, `vsdirector`, `vsimgui` |
| `help` | `gui`, `jsonpatcheslib`, `komet`, `launchergoauth`, `serverbridge`, `vsslssmoddebug` |

## 玩家使用

安装教学包后，角色首次创建并命名后会自动开始原版手册中的新手教程。手册教程页只保留一条新手流程，可查看步骤、跳过当前步骤或停止教程。停止后不会再次自动启动，仍可从手册继续或重玩。已有世界和玩家会沿用已保存的教程进度。

按键提示读取玩家当前控制绑定。饮水、文明菜单等步骤会在游戏确认相应操作后更新状态。制作步骤会检查背包物品或玩家观察的目标方块。具体操作以游戏内步骤文字为准，其他模组和服务器设置可能改变交互细节。

可实操的手册章节、模组说明页和相关物品页顶部会显示「开始教程」。教程按玩家正在查看的主题加入手册「教程」页，并在右上角跟踪当前目标。目标会检查背包物品、主手物品、放置方块、准星目标或指定按键。完成度会保存到当前世界和玩家，教程名称采用便于搜索的操作名称。

## 新手保护配置

首次启动后，可在服务端数据目录的 `ModConfig/seraphguide.json` 中修改保护开关，并重启服务器。

```json
{
  "BeginnerProtection": true
}
```

每位玩家在每个世界首次开始新手教程时，最多获得 **30 分钟**保护。右上角的红色小字显示剩余时间和操作限制。隐藏再显示教程、切换步骤或重复发送开始请求都不会重置倒计时。时间到后，保护和操作限制同时解除，教程保留进度并继续。

保护期间，生物会忽略玩家，其他玩家看不到其模型和名牌。常规伤害会被阻止，治疗仍有效。受保护的玩家不能攻击生物或其他玩家，也不能使用或拆除箱子、板条箱、木桶等储物容器。个人背包、制作台和篝火仍可正常使用。

完成、停止或重开教程，以及死亡、断线，都会提前结束保护，重新登录不会恢复保护。客户端每 5 秒确认一次教程状态，服务端连续 20 秒没有收到确认也会结束保护。关闭保护时开始教程同样会消耗首次资格。

服务器按连接身份与首次记录管理保护次数，教程进度沿用原版客户端教程接口。第三方模组直接修改生命值、自定义生物感知或独立绘制的标记可能不受保护影响。

## 教学内容维护

整合包内容位于 `package/assets/seraphguidepackage/`。章节、教程目标和语言数据为 JSON，可独立于框架源码更新。教程目标由章节配方和实操步骤构建。新增目标时需要同时确认触发条件在游戏里可以监测，并同步维护中文和英文文案。

## 开发与测试

项目使用 .NET 10 SDK，构建时需要 Vintage Story 1.22.7 游戏程序集。默认游戏目录为 `D:\MVL\Release\1.22.7`，可通过 `GameDir` 属性覆盖。

```powershell
$env:PATH = "D:\MVL\Release\1.22.7\Lib;$env:PATH"
dotnet run --project tests/Checks.csproj -- --layout --gl
dotnet build -c Release
```

测试覆盖教程步骤与进度、配置与保护、语言键、布局和渲染检查。Release 构建按两份 `modinfo.json` 的版本号生成 ZIP，并自动部署到 `D:\MVL\Modpack\第一轮测试\Mods`。只修改文档时无需重新打包。

## 文档

- [English README](README_en.md)
- [更新日志](CHANGELOG.md)
- [教学内容维护指南](CONTENT-GUIDE.md)
- [MIT 许可证](LICENSE)
- [第三方版权与许可声明](THIRD-PARTY-NOTICES.md)

本项目原创代码、文档和配置以 MIT License 发布，版权归 HansJack 所有。第三方依赖、游戏程序集和运行时读取的游戏或模组资源仍由各自权利人管理，详见[第三方声明](THIRD-PARTY-NOTICES.md)。
