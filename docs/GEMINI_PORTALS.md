# 地图连接入口与地标建筑 · Gemini 美术补图清单

> **自动热替换机制**：`WorldPresenter.Portals.cs` 已就绪，当前先用工程内已有高精石拱/双锁门/格栅作为默认外观；你用 Gemini App 生成以下 **6 张**透明底入口建筑素材，去背并放入 `ChronoEchoUnity\Assets\Resources\Art\Sliced\Portals\` 后，游戏会**零代码自动替换**为专属空洞骑士式标志建筑入口！

- **统一色板**：`#10131F` 最深轮廓、`#191F30` 暗部、`#283449` 工业暗蓝、`#43536A` 金属中灰、`#758599` 边缘高光、`#895447` 铁锈棕、`#E6AD59` 琥珀入口暖灯、`#45D6CF` 时序青微光。
- **抠图要求**：全部采用**绝对纯色 `#FF00FF` 品红背景**（无渐变、无外部发光羽化溢到品红底、无地面阴影），正侧视 2D 像素风。

---

## 1. `portal_tower_arch.png`（报时塔 / 档案馆 / 高架石拱门）
- **尺寸**：`128×160`（单张，底部严格对齐地面）
- **用途**：`stage-1 ↔ 废弃报时塔`、`canal ↔ stage-2 档案馆` 等标志性石砌拱门入口
- **Gemini Prompt**：
```text
2D side-scroller pixel art architectural gothic-industrial stone archway doorway (128x160, bottom-aligned to floor), weathered blue-gray ashlar masonry (#283449, #43536A, #758599), recessed dark shadowed interior passage inviting players to enter like Hollow Knight doorways, carved brass clockwork keystone and a small warm amber lantern (#E6AD59) hanging above the arch, crisp dark outline (#10131F), NO characters, NO floor shadow, NO fuzzy glow bleeding onto background, solid flat #FF00FF magenta background.
```

## 2. `portal_sewer_grate.png`（暗渠落水洞 / 排水井 / 泵轮井拱口）
- **尺寸**：`128×128`（单张，底部对齐）
- **用途**：`aqueduct ↔ 废弃蓄水池`、`roofs ↔ canal`、`canal ↔ 三号排水井`
- **Gemini Prompt**：
```text
2D side-scroller pixel art industrial sewer culvert entrance arch (128x128, bottom-aligned), riveted rusted iron ring frame (#895447, #43536A) set into damp mossy brick masonry, half-raised iron portcullis grate revealing a deep dark misty passage with faint cyan water reflection (#45D6CF) inside, crisp pixel grid, dark outline (#10131F), NO characters, NO anti-aliasing, solid flat #FF00FF magenta background.
```

## 3. `portal_iron_door_closed.png`（上锁铁门 / 主闸未放行）
- **尺寸**：`128×160`（单张，底部对齐）
- **用途**：尚未从另一侧解锁的单向捷径铁门（一眼可读「已锁闭」）
- **Gemini Prompt**：
```text
2D side-scroller pixel art heavy locked industrial iron bulkhead door (128x160, bottom-aligned) inside a stone doorframe, thick bolted steel plates (#283449, #43536A), crossed heavy rusted chains and a dim red-iron mechanical padlock (#895447), clearly readable as sealed/locked from this side, crisp dark outline (#10131F), NO characters, NO text, NO anti-aliasing, solid flat #FF00FF magenta background.
```

## 4. `portal_iron_door_open.png`（已解锁铁门 / 井底铁门开启态）
- **尺寸**：`128×160`（单张，底部对齐，与上张严格同框对齐）
- **用途**：解锁后的铁门入口（暖灯亮起、门扉敞开）
- **Gemini Prompt**：
```text
2D side-scroller pixel art unlocked open industrial iron bulkhead doorway (128x160, bottom-aligned) matching the exact stone doorframe of a sealed bulkhead door, heavy steel door swung open to reveal a deep shadowed interior stairway lit by a warm amber wall sconce (#E6AD59) and soft cyan chrono indicator (#45D6CF), crisp dark outline (#10131F), NO characters, NO anti-aliasing, solid flat #FF00FF magenta background.
```

## 5. `portal_bell_rope.png`（钟索垂降架 / 断廊悬梯）
- **尺寸**：`96×160`（单张，底部对齐）
- **用途**：`pendulums ↔ 废弃报时塔` 钟索通路、`报时塔 ↔ roofs` 断廊
- **Gemini Prompt**：
```text
2D side-scroller pixel art weathered clocktower bell-rope hoist frame (96x160, bottom-aligned), tall riveted iron pulley arch with a thick braided hemp rope hanging down vertically and a small brass guide lantern (#E6AD59) mounted on the post, muted East Ring blue-steel and aged bronze palette (#283449, #758599, #895447), crisp dark outline (#10131F), NO characters, NO anti-aliasing, solid flat #FF00FF magenta background.
```

## 6. `portal_side_arch.png`（左右边缘主路/检修道过境门框）
- **尺寸**：`112×160`（单张，侧视半拱门框，适配左右边缘跨房入口）
- **用途**：所有主线房左/右边缘与上层检修捷径的物理门框，替代光秃秃的墙洞
- **Gemini Prompt**：
```text
2D side-scroller pixel art weathered stone-and-iron corridor gateway frame (112x160, bottom-aligned) designed to frame the left or right edge exit of a 2D platformer room like Hollow Knight, thick beveled stone pillars (#283449, #43536A), riveted iron lintel beam, subtle warm lantern sconce (#E6AD59) on the inner pillar, open transparent center passage, crisp dark outline (#10131F), NO characters, NO floor shadow, solid flat #FF00FF magenta background.
```
