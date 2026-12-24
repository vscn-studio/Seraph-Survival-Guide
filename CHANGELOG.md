# 更新日志 / Changelog

本文记录本仓库可确认的版本信息。版本号以两个模组各自的 `modinfo.json` 为准。

This file records confirmed release information for both mods. Versions are defined by their respective `modinfo.json` files.

## 1.0.6 — 2026-12-24

**中文**
- 右上角红色保护提示按可用宽度自动换行，倒计时后有空间时继续显示说明。数字变化时，文字保持原来的断行位置。
- 移除原版教程在红字末尾追加的换行，修正最后一行的间距和面板底部留白。

**English**
- The red protection notice now wraps to fit the HUD. Text continues after the countdown when space allows, and line breaks stay stable as the digits change.
- Removed the trailing tutorial separator that shifted the last line and added extra space at the bottom of the HUD.

## 1.0.5 — 2026-12-24

**中文**
- 修复右上角红色保护提示中数字和英文被中文逐字符换行的问题。
- 将保护提示改为紧凑的固定换行，移除多余的全角空格和垂直间距。

**English**
- Fixed digits and English words in the red protection notice breaking character by character under Chinese line wrapping.
- Made the protection notice use compact explicit lines and removed extra full-width spaces and vertical spacing.

## 1.0.4 — 2026-12-24

**中文**
- 每位玩家在每个世界只能获得一次新手保护，最长 30 分钟。服务端计时，刷新界面、重开教程或重新登录都无法重置倒计时。
- 右上角教程提示用红色小字显示剩余时间和操作限制。到期后解除隐匿、免伤和操作限制，教程从当前步骤继续。
- 保护期间禁止攻击生物和玩家，禁止使用或拆除箱子、板条箱、木桶等储物容器。
- 修复按住 Alt 点击教程提示中的「跳过本步」和「知道了」无响应的问题。

**English**
- Each player gets up to 30 minutes of beginner protection once per world. Refreshing the HUD, restarting the tutorial, or reconnecting cannot reset the server timer.
- The tutorial HUD shows the countdown and restrictions in small red text. When time runs out, concealment, damage immunity, and restrictions end. The tutorial continues from the current step.
- Protected players cannot attack creatures or players, or use or break storage containers such as chests, crates, and barrels.
- Fixed Alt-clicks on Skip and Got it in the tutorial HUD.

## 1.0.3 — 2026-12-24

**中文**
- 修复手册教程和右上角提示中显示 `vsslssmod:item-drainpot` 等内部编号的问题。物品和方块目标现在显示游戏原生图标。
- 支持通配符的目标会显示一个匹配变体的图标。找不到目标时会提示「目标不可用」。
- 补齐「看向方块」步骤的中英文提示。

**English**
- Fixed internal identifiers such as `vsslssmod:item-drainpot` appearing in handbook tutorials and the tutorial HUD. Item and block goals now show native game icons.
- Wildcard goals show an icon for a matching variant. If the target is unavailable, the tutorial says so.
- Added the missing Chinese and English prompts for steps that ask players to look at a block.

## 1.0.2 — 2026-12-23

**中文**
- 修复手册教程开始后无法取消的问题。
- 教程进行中点击顶部按钮现在会调用原生停止教程逻辑，保存进度并关闭右上角提示。
- 将进行中的按钮文案改为「停止教程」并同步更新中英文语言文件。

**English**
- Fixed handbook tutorials so they can be cancelled after starting.
- The top button now calls the native stop-tutorial operation, saves progress, and closes the upper-right tutorial HUD.
- Changed the active button label to “Stop tutorial” in English and Chinese.

## 1.0.1 — 2026-12-23

**中文**
- 移除手册顶部的可视化按钮、可视化弹窗及其专用界面文案。
- 将手册入口改为「开始教程」，并把整合包中的实操内容注册到原生教程系统。
- 教程显示在手册「教程」页，并在右上角跟踪当前目标和进度。
- 增加背包物品、主手物品、方块放置、准星目标和快捷键等可监测目标。
- 教程名称改为便于玩家搜索的操作名称，章节配方也会生成对应的收集或放置目标。
- 更新中英文说明、教程维护文档和测试覆盖。

**English**
- Removed the handbook visualization button, visualization dialog, and dedicated visualization strings.
- Replaced the handbook entry with “Start tutorial” and registered the modpack’s hands-on content with the native tutorial system.
- Added tutorial pages and upper-right HUD tracking for practical goals.
- Added detectable goals for inventory items, held items, placed blocks, looked-at blocks, and hotkeys.
- Renamed tutorials with searchable action names and generated collection or placement goals for chapter recipes.
- Updated documentation, translations, and automated checks.

## 1.0.0 — 2026-12-16

**中文**
- `seraphguide` 底层模组，接入原版新手流程，提供服务端新手保护和手册教程入口。
- `seraphguidepackage` 教学内容模组，提供整合包章节、步骤和实操内容。
- 双端支持，适配 Vintage Story 1.22.7。
- 教程步骤按玩家当前控制设置显示按键，并根据教程事件、背包物品和目标方块推进。

**English**
- Added the `seraphguide` framework mod with first-steps integration, beginner protection, and handbook tutorial entry points.
- Added the `seraphguidepackage` content mod with modpack chapters, tutorial steps, and practical content.
- Added universal client-and-server support for Vintage Story 1.22.7.
- Tutorial steps use the player’s current bindings and advance from tutorial events, inventory items, and targeted blocks.
