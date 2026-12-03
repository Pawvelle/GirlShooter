# Harbor Night Patrol

用 Unity `6000.6.10f1` 载入 `Assets/Scenes/Main.unity` 并进入 Play Mode。按 Enter 或点击英文标题卡进入射击场。四台 Kite-04 机械犬同时进场，全部击倒即可结束本轮，随时可以重新开始。

| 按键 | 操作 |
| --- | --- |
| WASD / 鼠标 | 移动 / 转向 |
| 左键 / 右键按住 | 射击 / 过肩瞄准 |
| Shift / C / 空格 | 向前冲刺 / 切换蹲姿 / 跳跃 |
| R / V / Q | 换弹 / 单发与全自动切换 / 切换过肩方向 |
| Esc | 暂停，调整音量与鼠标灵敏度 |

弹匣容量 30 发。瞄准时镜头平滑收近，奔跑时角色压低枪身。单发模式会短暂缓存点射输入。子弹从枪口发出，墙体与掩体可以挡弹。HUD 显示角色状态、换弹进度、来弹方向和命中状态，回合结束后显示用时与命中率。

## 开发

- `Assets/Scripts/Harbor` 包含第三人称战斗、人机、持枪动作、界面和港区后处理。
- `Assets/Editor/HarborStage.cs` 是主场景生成入口。Unity 菜单 **GirlShooter → Rebuild Harbor Art** 重建主场景、材质、灯光和导航。完整生成使用 **Rebuild Harbor District**。
- [港区全图美术重制](docs/HARBOR_DISTRICT_RENDER.md) 记录第三轮环境、光影与爆炸特效的实机验收画面。
- [04 号码头午后标杆](docs/PIER04_AFTERNOON.md) 记录本轮核心资产、同机位对比和实机特写。
- [第一轮港区美术与渲染规范](docs/ART_DIRECTION.md) 记录蓝调夜间方案和基准采集方法。
- `Assets/Characters/Harbor` 存放人形底模与蒙皮服装，`Assets/Env/Harbor` 存放环境和项目素材。
- `Archive/HarborV1/Main.unity.bak` 和 `Archive/PreHarbor/Main.unity.bak` 存有前两套场景备份。

## 素材

- 当前主角采用 pixiv / VRoid Project 的 Vita（β AvatarSample 3），在 Unity 中适配了项目的人形动作、双手持枪与装备。项目中原有的 Darkness 与 Vivi 底模仍可用于查看旧场景。 [Vita 的官方 CC0 声明](https://vroid.pixiv.help/hc/en-us/articles/360014900113) · [VRM 下载来源](https://opengameart.org/content/vroid-studio-cc0-models)
- Kite-04 机械犬的网格、四足关节控制和受击碰撞由项目制作。
- 人形走路、奔跑与待机动作来自项目已有的 Unity-Chan 资源，由 Unity Technologies Japan 提供（© UTJ/UCL）。 [Unity-Chan 许可](https://unity3d.jp/unity-chan/license?lang=en)
- 道路和人行道分别使用 Poly Haven 的两款 CC0 材质。 [Asphalt 02](https://polyhaven.com/a/asphalt_02) · [Concrete Pavement 02](https://polyhaven.com/a/concrete_pavement_02)
- 主街拱廊、北侧渡轮工场、弧形装卸棚和港区装备由项目制作。
- 部分背景建筑、空调外机、花箱和路桩来自 Quaternius 的 Downtown City MegaKit，植被来自该作者的 Stylized Nature MegaKit，均为 CC0。 [城市素材](https://quaternius.com/packs/downtowncitymegakit.html) · [植被素材](https://quaternius.itch.io/stylized-nature-megakit)
- 港务车使用 Innerscene 的 CC0 Delivery Van。 [原始模型与许可](https://www.innerscene.com/tools/library/3d-parts/delivery-van-131990b3)
- 滨港布局、有坡道的市场通廊、HBR-30 武器和枪声由项目自制。射击手感参考 PUBG 的开镜、散布和弹道。 [PUBG 官方操作说明](https://support.pubg.com/hc/en-us/articles/360002074913-What-are-the-basic-game-commands)

- 拱廊的砖墙和石材使用 Poly Haven 的 CC0 材质。 [Sandstone Brick Wall 01](https://polyhaven.com/a/sandstone_brick_wall_01) · [Old Sandstone 02](https://polyhaven.com/a/old_sandstone_02)
- 开场使用嵌入的 EB Garamond Regular 400，界面使用 Noto Serif SC 与 Noto Sans SC 的子集。SIL OFL 许可随字体保存在项目中。 [EB Garamond 上游](https://github.com/google/fonts/tree/main/ofl/ebgaramond)
- 装卸棚的桥式起重机与手推车使用 Poly Haven 的 CC0 模型。 [Overhead Crane](https://polyhaven.com/a/overhead_crane) · [Hand Truck](https://polyhaven.com/a/hand_truck)
