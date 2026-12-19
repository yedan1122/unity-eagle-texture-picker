# P4 材质标题同行入口 · API 可行性与版本适配记录

> **当前状态更新（本轮）**：新增可停用候选 `MaterialHeaderEntryAdapter`
> - 仅允许 `2023.1.20f1c1`，严格反射校验 `EditorGUIUtility+HeaderItemDelegate`、`s_EditorHeaderItemsMethods`、`DrawEditorHeaderItems` 后，仅向 Unity 已初始化的私有列表追加本插件委托；
> - 注册/重复注册不重复追加/停用仅移除自身/重新启用 已由真实 Unity 自动化测试验证；
> - 成功启用时抑制旧 `finishedDefaultHeaderGUI` 额外行；失配或停用时恢复旧入口；
> - **真实 TA_Work Inspector 尚未加载到该程序集（仍为旧额外行）；图标位置、头部高度、原生图标避让、真实点击目标选择、多对象、锁定/多 Inspector、DPI 与 2022.3 均未通过实屏验证。**
>
> 以下“未实现/尚无路径”记录是候选出现前的基线分析，保留供审查；本轮新候选不改变其中关于公开 `finishedDefaultHeaderGUI`、`OnPostIconGUI`、`OnHeaderTitleGUI` 的限制结论。

日期：2026-12-19  
核对目标：Unity 2023.1.20f1c1 `UnityEditor.CoreModule.dll` 反射元数据，以及 UnityCsReference `2022.3` 的 `Editor.cs` / `MaterialEditor.cs`。这是源码/元数据核对，不是 2022.3 实机证据。

## 结论

截至本轮，**没有找到可安全交付的公开 API 把插件按钮放进 Material Inspector 标题第一行、名称右侧且位于帮助/预设图标左侧**。因此 `MaterialHeaderEntryAdapter` 不冒充完成，旧 `finishedDefaultHeaderGUI` 额外按钮行也未被说成同行入口。

## 具体事实

1. 公开 `Editor.finishedDefaultHeaderGUI`
   - 签名：`event Action<Editor>`。
   - UnityCsReference `Editor.DrawHeader()`：它在该 editor 的 `OnHeaderGUI()` 完成后调用，并包在 `BaseStyles.postLargeHeaderBackground` 的额外垂直区域中。
   - 因此当前 `EagleTexturePickerInspectorEntry.DrawHeaderButton` 会新增高度；它可提供入口，但不是标题第一行右侧槽位。

2. 反射到的内部静态钩子 `Editor.OnPostIconGUI`
   - 委托：`internal delegate void OnEditorGUIDelegate(Editor editor, Rect drawRect)`。
   - 参考源码 `DrawPostIconContent(Rect iconRect)` 只在 `Event.current.type == EventType.Repaint` 时调用，且传入 16×16 的图标右下角覆盖矩形（向右突出 4px、向下 1px）。
   - 它既不提供名称右侧的标题栏矩形，也不在 MouseDown/KeyDown 等事件调用，不能直接承载可点击、键盘可达的标题行按钮；把它当作“同行入口已实现”会是虚假验收。

3. `Editor.OnHeaderTitleGUI(Rect titleRect, string header)`
   - 是内部虚方法，标题区域由 `Editor.DrawHeaderGUI` 计算，标题文本画在 icon 右侧、帮助与设置控件之前的 `titleRect`。
   - `MaterialEditor` 没有公开可注册的标题绘制槽；普通插件不能替换 Unity 内置 `MaterialEditor` 的该方法，也不应更改全局 Editor 皮肤。

4. `MaterialEditor.OnHeaderControlsGUI()` / `customShaderGUI`
   - 覆盖的是材质头部控件区域（Shader 下拉/Edit 等），不是可用于插件插入任意图标的公共扩展点。
   - `ShaderGUI.OnGUI(MaterialEditor, MaterialProperty[])` 在材质属性正文绘制，不在头部标题第一行；从其中扩展会依赖内部布局、与内置控件争用并影响 ShaderGUI 行为。

5. `Editor.finishedDefaultHeaderGUI` 不能通过缩小负数 Space 把按钮移到标题第一行：它位于默认头部之后的独立区域，负间距属于内部样式的未保证布局，不足以做跨版本稳定交付。

## 若继续实现需要的版本限定方案（尚未执行）

- 先确认 Unity 2023.1 与目标 2022.3.62f2c1 是否存在官方支持的 Inspector 标题扩展 API；仅当目标版本提供公开槽位时才用公开接口实现。
- 如没有公开槽位，需要单独的、版本锁定的内部适配（例如按版本验证的 MaterialEditor 实例钩子），必须：
  1. 保留 `MaterialEditor`、`ShaderGUI`、多对象、锁定 Inspector、Undo；
  2. 仅在 rect 预留范围内绘制，基线为当前头部高度、不增加一行、不遮挡内置帮助/预设图标；
  3. 在 2023.1 与指定 2022.3.62f2c1 的实屏做位置、总高度、DPI、键盘焦点与失败回退验收；
  4. 反射签名不匹配时禁用并回退到顶层 `Eagle` 菜单/明确原因，不能静默破坏 Inspector。
- 当前环境：桌面 CUA 可截图/后台点击，但前台键盘受限；Unity 2022.3.62f2c1 不存在。因此方案 1 的实屏测量与方案 2 的安全交付均不能在本轮完成。

## 当前保留的入口（不得标为 P4 通过）

- Unity 顶层 `Eagle/纹理选择器`、`Eagle/设置导入目录…`（真实菜单属性回归已过；实际原生菜单点击未验）。
- 字段 `[EagleTexture]` 的 PropertyDrawer 内 `EAGLE` 按钮。
- 旧 `finishedDefaultHeaderGUI` Inspector 额外按钮行：仍存在，属于**未迁移的 legacy 入口**，明确不计为图 4 同行入口完成。
