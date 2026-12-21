# 更新提醒与「关于与帮助」实现记录（P1–P2）

日期：2026-12-21

状态：**已实现，未发新版本。** 本列为方案中的 P1–P2；P3/P4 的下载校验与 LocalTarball 自动安装尚未启用。

## 已实现

### 顶部入口

- 窗口内容区顶部工具栏最右端新增常驻 `关于与帮助` 按钮（现有 Info 图标），点击打开关于面板。
- 条件更新按钮：只有 `PickerUpdateState.Available` 且拿到正式 Release 信息时才显示，文案 `更新 vX.Y.Z`，蓝色线性 Refresh 图标 + 文字；无更新、检查中、失败均完全隐藏（不保留灰色占位）。
- 窄窗口/工具栏空间不足时使用同一常驻入口查看更新；没有改动原生 Unity 标题栏，也未使用 Win32 或反射注入。
- Unity 顶层菜单新增 `Eagle/关于与帮助…`、`Eagle/检查更新…`；没有把产品信息或捐赠塞进图片/材质右键菜单。

### 更新检查

- `Editor/Services/PickerUpdateService.cs` 使用匿名 GitHub Releases API；不包含 PAT，不发送 Authorization。
- `Editor/Core/PickerUpdateCore.cs`：SemVer、稳定版过滤（`draft=false`、`prerelease=false`）、正式 `.tgz` 与校验依据（asset digest 或 `SHA256SUMS.txt`）必须存在；只接受 GitHub 仓库的 release 链接；最高正式版高于当前版才提示，降级/同版不提示。
- 缓存键 `EagleTextureBridge.UpdateCache.v1`：自动检查 24 小时内不重复；窗口创建后静置约 3 秒才检查，避免构造/测试阻塞。批处理环境不自动检查。
- 手动「检查更新」总是可触发（检查中按钮禁用）。网络/HTTP/解析失败返回 `Failed` 且不显示更新图标，不误报“已是最新”。
- 当前版本和安装来源来自 `PackageInfo`（读不到时回退 `0.6.1` / 未识别）；来源显示中文，不直接暴露内部枚举。
- 本版更新面板只提供「查看 vX 发行说明」「下载更新包」的外部浏览器链接，**不下载到本机、不校验文件、不改 manifest、不自动安装**。所以不会覆盖现有版本，也不承诺一键更新。

### 关于与帮助面板

复用现有 popup layer（仍是模态、Esc/点击遮罩关闭、关闭后恢复背景焦点），内容分组：

1. 产品名、`当前版本 v0.6.1 · 安装来源`。
2. 版本与更新：状态、上次检查时间、可选新版说明/发行说明/下载链接、检查更新。
3. 帮助与反馈：使用说明与快捷键、安装迁移与常见问题、问题反馈、GitHub 仓库、第三方许可与致谢。
4. 排障：诊断信息说明 + 「复制诊断信息」。只含插件版本、Unity 版本、系统版本、安装来源、更新状态、最近错误类别/检查时间；不含项目路径、EAGLE 素材库名称、素材 ID、场景/材质名、用户名、Token。不上传。
5. 免费使用与自愿支持：`Eagle Texture Bridge 免费使用。…是否支持完全自愿，不影响任何功能、版本更新或使用权限。` 支持页链接为空时**不显示按钮**，避免打开虚构/无关地址。

### 支持链接

`PickerToolLinks.SupportUrl` 当前为空。待作者提供真实支持页（建议爱发电）后只改这一处常量即可显示 `自愿支持作者` 按钮；不改变免费承诺，不做弹窗、不要求输入金额，不支持功能解锁。README/Release 的支持说明待链接后补。

## P0 已落地（2026-12-21，后续）

- 按用户选择：**主仓库公开**；项目自有源代码采用 **MIT License**（`LICENSE`、`package.json` 的 `license: MIT`、README 已同步），AI Canvas Line 图标明确不适用 MIT，仍按 `Third Party Notices.md` 的条款使用。
- 支持页链接按用户选择**暂不启用**；`PickerToolLinks.SupportUrl` 仍为空，面板只显示免费使用与自愿支持文案。
- 公开后核验：GitHub license API 返回 `MIT | LICENSE`；无认证的 Releases API 返回 HTTP **200**，最新 tag `v0.6.1`、draft=false、prerelease=false；Unity 内的真实检查从之前的 `Failed/http-404` 变为 **`UpToDate`、`当前已是最新版本 v0.6.1`、更新按钮隐藏**。
- 之前私有仓库时捕获的 404 失败路径仍保留为 [失败态截图](../acceptance/evidence/v062-update-help/about-update-failed-private-repo.png) 与验证记录，作为“失败不误报最新”的证据。

## 仍未做

- 没有一键安装、没有下载到磁盘、没有 SHA-256 本地校验、没有 UPM 重装/域重载/回滚；这些是后续 P3/P4。
- 没有发新 tag/Release，包版本仍为 0.6.1。当前公开发布的最新安装包仍未包含这轮“更新提醒/关于与帮助”代码；要交付给用户需另做下一版本。

## 验证

- Unity 2022.3.62f2c1 编译：isCompiling=false，Console errors=0。
- 运行态：Help、Update 对象存在；真实 GitHub HTTP 失败 → `Failed`/`http-404`/更新按钮隐藏；真实 GitHub Releases JSON（通过 gh 拉取的正式版元数据）→ `UpToDate | 当前已是最新版本 v0.6.1`。
- 合成 `v9.9.9` 新版 JSON → `Available | 发现新版本 v9.9.9`；注入现有 View 后按钮显示 `更新 v9.9.9`，关于面板显示状态、发行说明/下载按钮。截图：[模拟新版状态（合成 JSON）](../acceptance/evidence/v062-update-help/about-update-available-synthetic.png)。真实私有仓库 404 状态：[失败即隐藏更新按钮](../acceptance/evidence/v062-update-help/about-update-failed-private-repo.png)。
- 关于面板实测宽 440、高 554，标题 `关于与帮助`，含 10 个按钮（检查/发行说明/说明/安装/反馈/仓库/许可/诊断/关闭等）；关闭后打开原布局菜单恢复宽 314，证明没有把 About 的 inline width 留在共享 popup 上。
- 菜单：`Eagle/关于与帮助…` 返回 true 且 `IsAboutOpen=true`；`Eagle/检查更新…` 返回 true、打开面板并进入 Checking，随后真实请求返回 Failed/http-404。
- `Tests/Editor/PickerUpdateAndToolInfoTests.cs` 新增 11 项：SemVer 数字比较/非法值、稳定版/草稿/预发布/缺资产过滤、没有校验依据不提示、GitHub 外链拒绝、24h 缓存新鲜度、来源中文名、诊断脱敏与失败不误报、HttpClient 404 不误报且不带 Authorization、有效 JSON 可用。已把测试编译为 netstandard2.1 并在当前 Unity 进程中逐项运行：**11/11 通过**；结果见 [unit-test-harness-result.txt](../acceptance/evidence/v062-update-help/unit-test-harness-result.txt)。

## 帮助图标清晰度修复（2026-12-21，后续）

- 用户反馈右上角 Info / 关于与帮助图标模糊。根因是按钮为 28×28，但 `Info` 是为菜单行设计的 16 逻辑像素图标：原实现把它直接设为 Button 的背景图并受 `.v2-toolbar-icon-button` 的 `scale-to-fit` 影响，16×16 被拉伸到 28×28。
- 改为 UXML 在按钮内放 `v2-toolbar-help-icon` 16×16 子元素；按钮的 28×28 点击区不变，子元素 `picking-mode=Ignore`，背景图使用 `PickerIcons.Get(PickerIconKind.Info, pp)` 的对应密度（d100=16 / d125=20 / d150=24 / d200=32 物理像素）。不再用按钮文字占位 `?`，也不再设置 Button 自身背景图。
- Unity 2022.3.62f2c1 运行态实测：按钮 resolved 28×28、子图 resolved 16×16、纹理 `EagleIcon_Info_d100` 16×16；重新截图与放大裁切见 `E:/DeedSeedWorkState/.research` 与 [help-icon-fixed-closeup.png](../acceptance/evidence/v062-update-help/help-icon-fixed-closeup.png)。编译 Console errors 0。

## 顶部工具栏右侧图标尺寸对齐（2026-12-21，后续）

- 用户指出右侧图标尺寸不匹配且当前过大。检查得到：排列（`Layout`）、筛选（`Filter`）、搜索（`Search`）的 d100 栅格是 28×28，旧实现按 28px 填满 Button；帮助 `Info` 的 d100 是 16×16。两者视觉大小相差明显。
- 统一方案：四个按钮都保留 **28×28** 的点击区，图标都放入 **16×16** 的 `v2-toolbar-icon-glyph` 子元素并居中（`justify-content: center; align-items: center`）。三个旧 28px 图标改用 d200 的 **56×56** 源图缩放绘制到 16px，避免把 28px 直接当 16px 或把 28px 放大。搜索按钮仍保留 `#F7F8F8` 白色 tint。
- Unity 2022.3.62f2c1 运行态实测（1× DPI）：
  - 排列：Button 28×28，glyph 16×16，`EagleIcon_Layout_d200` 56×56
  - 筛选：Button 28×28，glyph 16×16，`EagleIcon_Filter_d200` 56×56
  - 搜索：Button 28×28，glyph 16×16，`EagleIcon_Search_d200` 56×56
  - 帮助：Button 28×28，glyph 16×16，`EagleIcon_Info_d100` 16×16
- 截图见 [toolbar-glyph-matched-topbar.png](../acceptance/evidence/v062-update-help/toolbar-glyph-matched-topbar.png) 与 [toolbar-glyph-matched-workbench.png](../acceptance/evidence/v062-update-help/toolbar-glyph-matched-workbench.png)。
