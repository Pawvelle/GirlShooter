# 莉子的夜巡 · 滨港街区

用 Unity `6000.6.10f1` 打开本项目，载入 `Assets/Scenes/Main.unity` 并进入 Play Mode。按 Enter 或单击开始。首批四名对手被击倒后，第二批四名对手进场。

| 按键 | 操作 |
| --- | --- |
| WASD / 鼠标 | 移动 / 转向 |
| 左键 / 右键按住 | 射击 / 沿枪械照门开镜 |
| Shift / C / 空格 | 向前冲刺 / 切换蹲姿 / 跳跃 |
| R / V / Q | 换弹 / 单发与全自动切换 / 切换过肩方向 |
| Esc | 暂停或继续 |

武器弹匣容量 30 发。开镜、蹲姿、移动和连续开火会改变散布。子弹从枪口发出，飞行中受重力影响，墙体和掩体可以挡弹。人机沿烘焙的导航网格巡逻，发现玩家后会接近、寻找掩体并短连发。

主场景使用午夜港区灯光。窗内与招牌的发光材质、路灯的局部照明，以及水洼的实时平面反射均在 Play Mode 生效。

## 开发

- `Assets/Scripts/Harbor` 是当前第三人称玩法、角色持枪和导航加载代码。
- `Assets/Editor/HarborStage.cs` 与 `HarborDistrict.cs` 是场景生成代码。Unity 菜单 **GirlShooter → Rebuild Harbor District** 会按该代码重建主场景。
- `Assets/Characters/Harbor` 存放人形底模与蒙皮服装，`Assets/Env/Harbor` 存放武器、街区与材质资源。
- `Archive/HarborV1/Main.unity.bak` 存有第一次滨港改版的场景文件，`Archive/PreHarbor/Main.unity.bak` 存有此前的校园场景。

## 素材

- 莉子的人形底模来自 pixiv / VRoid Project 的 β AvatarSample 1 Darkness 版本。 [CC0 许可与角色说明](https://vroid.pixiv.help/hc/en-us/articles/360012381793)
- 人机的人形底模来自 pixiv / VRoid Project 的 β AvatarSample 2（Vivi）。 [CC0 许可与角色说明](https://vroid.pixiv.help/hc/en-us/articles/360014900273)
- 两个 VRM 文件来自 [OpenGameArt 的 VRoid CC0 汇集页](https://opengameart.org/content/vroid-studio-cc0-models)。
- 人形走路、奔跑与待机动作来自项目已有的 Unity-Chan 资源，由 Unity Technologies Japan 提供（© UTJ/UCL）。 [Unity-Chan 许可](https://unity3d.jp/unity-chan/license?lang=en)
- 道路和人行道分别使用 Poly Haven 的两款 CC0 材质。 [Asphalt 02](https://polyhaven.com/a/asphalt_02) · [Concrete Pavement 02](https://polyhaven.com/a/concrete_pavement_02)
- 两套巡逻服、护具、配件及织物法线由项目自制，保留底模的人形骨骼和表情网格。
- 街区建筑、空调外机、花箱和路桩来自 Quaternius 的 Downtown City MegaKit，植被来自该作者的 Stylized Nature MegaKit，均为 CC0。 [城市素材](https://quaternius.com/packs/downtowncitymegakit.html) · [植被素材](https://quaternius.itch.io/stylized-nature-megakit)
- 港务车使用 Innerscene 的 CC0 Delivery Van。 [原始模型与许可](https://www.innerscene.com/tools/library/3d-parts/delivery-van-131990b3)
- 滨港布局、有坡道的市场通廊、HBR-30 武器和枪声由项目自制。射击手感参考 PUBG 的开镜、散布和弹道。 [PUBG 官方操作说明](https://support.pubg.com/hc/en-us/articles/360002074913-What-are-the-basic-game-commands)
