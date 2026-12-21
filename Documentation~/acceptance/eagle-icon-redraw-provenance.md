> **历史记录 / 已废止（2026-12-21）**：这里的 EAGLE 原版路径重绘图标已从当前源码移除，并由 Line-Rebuild-01 图标集替代。当前来源与许可见 [Line-Rebuild-01 图标替换记录](v0.6.0-line-rebuild-01-icons.md)；本页只保留历史来源说明。

# Eagle 原版路径重绘图标来源与验证

## 方案

按用户选择“按原版路径精确重绘”：只从本机已安装 Eagle 的 `resources/app.asar` 读取深色主题 SVG 源文件作为几何参考，用 Inkscape 将原始 SVG 路径光栅化为自包含透明 PNG，放进插件的 `Editor/UI/Icons/`。运行时不读取 Eagle 安装目录，不复制原始 SVG 文件，也不使用第三方图标替代。

- 颜色保留原版 `#F7F8F8`。
- 为匹配现有命中区域，把原图标居中放入目标画布：24px→28px（偏移2）、14px→28px（偏移7）、10px→14px（偏移2）、16px→16px；输出为4×像素（工具栏112px、chevron56px、Import64px），渲染时由 UI Toolkit等比适配。
- PickerIcons.Get 通过 AssetDatabase 找到 `EagleIcon_<Kind>.png` 并返回导入的 Texture2D；找不到时（极端裸安装/纯桩）才回退旧的程序化近似图形。当前实际工作台图标均走重绘资产。
- 后续若对外分发，请按 Eagle 资产授权确认；本轮按用户明确要求在本地按原路径重绘并自包含着色。

## 映射与身份

| 插件资产 | 原版 asar 路径 | 原尺寸/目标画布 | SHA-256（派生 PNG） |
|---|---|---|---|
| `EagleIcon_Search.png` | `app/assets/images/dark/icons/ic_search.svg` | 14→28 | `41311a38b732a51b0216327640e2d9763231c93b26077684374fff9ce3899a2e` |
| `EagleIcon_Layout.png` | `app/assets/images/dark/icons/ic-toolbar-layout.svg` | 24→28 | `9e472b3b9a1974538896edc5523fb2c7de19b3fc38e2fe8657368a07b1b1ae82` |
| `EagleIcon_Filter.png` | `app/assets/images/dark/icons/ic-toolbar-filter.svg` | 24→28 | `7bc5a88f57aac13a4ee76ff2ccc93cae325369528ed7dd02aa14b0099d0577ae` |
| `EagleIcon_ChevronDown.png` | `app/assets/images/dark/icons/ic-toolbar-arrow-down.svg` | 10→14 | `b007c105b54e718ef3cda21577bd5ff6084d2fa0f61a86227d1972df56d0fb26` |
| `EagleIcon_Prev.png` | `app/assets/images/dark/icons/ic-toolbar-prev.svg` | 24→28 | `b437a1cb414b57bccb1ecfbb235e4ec7c27020134f01322a8dba8bebb1a6e4bc` |
| `EagleIcon_Next.png` | `app/assets/images/dark/icons/ic-toolbar-next.svg` | 24→28 | `bd7aea0f4b53b48556d9fd905fe2749786f51989dfdbebe316d02587d75313cf` |
| `EagleIcon_Import.png` | `app/assets/images/dark/icons/ic-inspector-export.svg`（托盘＋上箭头几何） | 16→16 | `0d3364373b761dd292c44d67f80f2e1a4188ce9e947321b5f48e24b238d7e53e` |
| `EagleIcon_SidebarAll.png` | `app/assets/images/dark/icons/context-menu/ic-sidebar-all.svg` | 16→16 | `52e1bb5adb817a29c1bd311bfd05d20a19ccaff79d73f456f48f8eaf43036d3c` |
| `EagleIcon_SidebarUnfiled.png` | `app/assets/images/dark/icons/context-menu/ic-sidebar-unfiled.svg` | 16→16 | `1903df84f528abbd610afa1f52b09db778e83a9d1305f4dd563731876aae494c` |
| `EagleIcon_SidebarUntagged.png` | `app/assets/images/dark/icons/context-menu/ic-sidebar-untagged.svg` | 16→16 | `ad6ee2b9b94a2211381203fd94972aa3d9996ee21e7130212741e7325745c202` |
| `EagleIcon_LibraryLogo.png` | `app/assets/images/dark/icons/context-menu/ic-library-logo.svg`（原版蓝渐变图标） | 16×17→24×26 | `cfd790e68369fab4ddb2b0ea0c03d8d719f566880b18d45a1f0a4e9effe93cfa` |
| `EagleIcon_ToggleSidebar.png` | `app/assets/images/dark/icons/ic_toggle-sidebar.svg` | 原14px图标居中到24×24（偏移5），96px base | `e825aadffc4138f2f6dad8e0e09a2b4e3e84740448ee4453ab66437ab07dd924` |
| `EagleIcon_FolderClose.png` | `app/assets/images/base/mask-icons/ic_folder-close.png`（`icons.css`的`.icon-folder-close` mask） | 原40×40 alpha mask→白色RGBA，Unity导入32px显示16 | `d99012d9c6fd3218abbc149598bec0d26d40fb73ccc4e4dd560554e1c425ad92` |
| `EagleIcon_FolderOpen.png` | `app/assets/images/base/mask-icons/ic_folder-open.png`（`.icon-folder-open` mask） | 原40×40 alpha mask→白色RGBA，Unity导入32px显示16 | `cad0735e4966840cbbb8ca9c437c25106add7cfbe576ba7b48172576928afd44` |
| `EagleIcon_Add.png` | `app/assets/images/dark/icons/ic_add.svg`（15×15 evenodd 加号填充路径） | 15→15，60px输出，显示15px | `218776404201553d7232c212e2d6b5ac06ffa8152beb0c4327f97af0255a0739` |
| `EagleIcon_Refresh.png` | `app/assets/images/dark/icons/ic_refresh.svg`（12×12双循环箭头） | 规范16×16居中偏移2，64px base | `c50ab77b3bbfdb4d900bb0fea807acc65b4638c39815ecb8e8597505775e1722` |
| `EagleIcon_Tag.png` | `app/assets/images/dark/icons/ic-prop-tag.svg`（16×16书签轮廓） | 16×16，64px base | `b92776b92bbec759294fb1db906824151b72aedcbd29ca49d7ade5632def058f` |
| `EagleIcon_MoreDots.png` | `app/assets/images/dark/icons/ic-more.svg`（10×2三点） | 规范16×16居中偏移(3,7)，64px base | `312bcb15dd51d7436cd9af2023cfda5d1eeeb6a4a67612174cfe8bcea91b488c` |
| `EagleIcon_OpenExternal.png` | `app/assets/images/dark/icons/ic-toolbar-open-default.svg`（14×14外开方框箭头） | 规范16×16居中偏移1，64px base | `27711787003bad2961b47c7c5631c34a7c4587f215b5471a3ff5e553f2534b51` |
| `EagleIcon_ZoomIn.png` | `app/assets/images/dark/icons/ic-toolbar-zoom-in.svg`（23×23画布内9×9加号） | 23×23，92px base；四密度直接矢量光栅 | `b51592e7ccfc416ab3e21098522e5ac918cfd28922659cbd2c1a5e5971ecf6b4` |
| `EagleIcon_ZoomOut.png` | `app/assets/images/dark/icons/ic-toolbar-zoom-out.svg`（23×23画布内9×1减号） | 23×23，92px base；四密度直接矢量光栅 | `781eeb838230669f9ed5051b3af4586f861d114107df97453119e4c4354c73df` |
| `EagleIcon_BrandE.png` | 原创品牌组合：参考用户图2的蓝渐变圆角框＋白色块状E（非Eagle原始路径复制） | 16×16图标逻辑画布；base64px；d100/125/150/200分别16/20/24/32px，逐尺寸像素对齐E笔画 | base `d32ca584ddcc23d523a7e547e801424fe9ab854ee7b2621aaf92530663def001`；d100 `d936425e866d26de3350f28dd52a2e8e8366957218c6e2c492ba42f66d721077`；d200 `948fbd07035195567b54bffe9c8d75742797237cc8b0a21b3dd28955333b2d5a` |

原版 `ic-toolbar-layout.svg` 几何：rect x=5.5 y=5.5 width=13 height=13 rx=2.5 stroke；内部横栏 x=6..18 y=9..10、竖栏 x=9..10 y=9..19。原版 Filter 为 evenodd 填充路径；Search 为圆环＋斜柄；chevron为10×10 filled path。派生 PNG 的透明背景可在深色主题上保持真实线宽和抗锯齿。

## 接入

- 顶部返回/前进：原版24px chevron路径资产，按钮28×28。
- 顶部排列方式：原版布局窗口路径资产。
- 顶部筛选工具：原版漏斗路径资产。
- 搜索框：原版14px放大镜资产；旁边为原版10px下拉箭头资产。
- Inspector 次级导入按钮：包装行 `v2-inspector-apply-row` 内由 Image（原版托盘上箭头路径资产）＋ Caption（真实 `导入图片/导入并应用/正在应用` 状态）＋覆盖全行的透明 Button（保留启用/禁用、Enter、tooltip与业务）。背景/文案/尺寸沿用前一轮原生实测 `#2B2C2F`、28px、#F7F8F8。

## 自动化与实屏

- `V22DisplayAndMenuTests.PickerIcons...`：活动图标 Get 必须返回名为 `EagleIcon_<Kind>` 的导入资产、方形、≥56px，证明不是旧手绘近似。
- 全套真实无图形：**78 = 69通过 + 9跳过，0失败**；真实图形panel **3/3通过**；API桩0/0。
- 真机 TA_Work 1487×763：工具栏四个路径资产、返回/前进、下拉箭头与导入按钮托盘箭头全部真实显示：[eagle-live/26-plugin-original-path-redrawn-icons-1487x763.png](./evidence/eagle-live/26-plugin-original-path-redrawn-icons-1487x763.png)。
- 第二批：左侧“全部/未分类/未标签”使用原版16×16路径资产（普通态opacity 0.68，当前行1.0）；图库标识使用原版蓝色渐变`ic-library-logo.svg`路径重绘。真实画面：[eagle-live/27-plugin-original-path-sidebar-icons-1487x763.png](./evidence/eagle-live/27-plugin-original-path-sidebar-icons-1487x763.png)。尚未实现的最近/随机/社区/标签管理/回收站未用假图标占位；原生文件夹行图标与顶部汉堡/加号等仍待定位或接入。
- 第三批：`ic_toggle-sidebar.svg`原版14×14矩形+竖栏路径，居中到16×16输出64px；接入我的图库标题右侧、真实折叠左栏的业务按钮（点击写`showLeftSidebar=false`持久化并回流；排列方式→显示侧栏恢复ON已验证）。见 [plan section30](./eagle-live-parity-plan.md)。
- 第四批：原版文件夹行不是SVG，而是 `icons.css` 对`ic_folder-close.png`/`ic_folder-open.png` 40×40透明mask着色；按其原始alpha生成白色自包含PNG（未改轮廓），Unity NPOT导入32px、界面显示16。展开的有子目录节点用Open，折叠/叶子用Close。见 [plan section31](./eagle-live-parity-plan.md)。
- **重要修复（用户发现图标内部发黑）**：上述四个源SVG的根节点带`fill="none"`，首次转PNG时去掉了根节点却没有把`fill="none"`传给包装的`<g>`，未显式写fill的rect/path继承默认黑色→中心透明区域实际变成不透明黑。重新以`<g fill="none" ...>`生成Layout/LibraryLogo/SidebarAll/ToggleSidebar，保留各自显式fill/stroke；四张图新SHA-256已更新到上表。全量14个图标逐像素审计：opaque alpha>=16的近黑像素均为0，透明区也非黑RGB。
- 第五批：`EagleIcon_Add.png`按原版15×15 `ic_add.svg` evenodd加号路径重绘（显式#F7F8F8 fill），60px输出显示15px；已通过同一逐像素近黑=0审计，用于右Inspector“添加标签”图标。
- **清晰度密度套件**：每个活动图标提供独立物理密度PNG `EagleIcon_<Kind>_d100/d125/d150/d200.png`（15×4=60），由修正后的透明base经Lanczos缩至实际显示尺寸（如28×28、16×16、15×15、24×26；ToggleSidebar base改为24×24且14px原图标居中）。PickerIcons.Get按pixelsPerPoint选择100/125/150/200桶，不再把4×基础图交给UI缩4:1或把16px拉伸成24px。60张变体均已写TextureImporter meta：enableMipMap0、nPOTScale0（精确非二次幂尺寸）、alphaIsTransparency1、textureCompression0，避免mip和NPOT重采样发糊。全量manifest：[eagle-icon-density-manifest.txt](./evidence/eagle-icon-density-manifest.txt)。
- 第六批：新增4个原版菜单命令图标Refresh/Tag/MoreDots/OpenExternal，写入16×16规范画布并各生成4档精确密度；活动图标变为19×4=76张密度PNG。manifest已更新为76项；新图标近黑内部0。
- 第七批：工具栏缩放减/加不再用字体符号，按原版`ic-toolbar-zoom-out/in.svg`23×23路径直接重绘；d100成品减号9×1、加号9×9、maxAlpha255，与原生可见尺寸完全一致。四密度直接由矢量光栅保持1px线芯。活动图标21×4=84张，manifest更新。
- 第八批：`EagleIcon_BrandE`为原创蓝框白E窗口品牌图标；透明圆角外alpha0 RGB写亮蓝避免黑晕，d100包含36个纯白不透明像素、64个蓝色不透明像素，白色E笔画为整数像素无重采样模糊。活动图标22×4=88张，manifest更新；仅用于EditorWindow `titleContent.image`，不替换原生素材／业务。
