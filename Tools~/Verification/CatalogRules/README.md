# CatalogRules（纯 .NET 目录规则验证）

本测试项目直接链接以下生产源码，不引用 UnityEngine / UnityEditor：

- `Editor/EagleTexturePicker.Models.cs`
- `Editor/Core/CatalogSnapshot.cs`
- `Editor/Core/CatalogQueryEngine.cs`

## 运行

```powershell
Set-Location Q:\Products\DeepSeedWorkStatesion\unity-eagle-texture-picker\Tools~\Verification\CatalogRules
& 'Q:\Products\DeepSeedWorkStatesion\.tools\dotnet\dotnet.exe' test --nologo
```

`NuGet.Config` 固定使用 nuget.org（仓库默认未配置 NuGet 源）。首次运行需要还原
`Microsoft.NET.Test.Sdk`、`xunit`、`xunit.runner.visualstudio`；这些包只落在用户级
NuGet 缓存与本目录被忽略的 `bin/`、`obj/` 中。测试项目使用 C# 9 编译生产文件，
以保持与 Unity 2022.3 的语法兼容。

## 覆盖

- 快照构建：null / deleted / 空 id / 重复 id、name/ext 规范化、库身份与显示字段。
- 三层文件夹树：根、父、子、路径、子孙计数、重复/空文件夹 id 与环保护。
- 搜索：空白/逗号分词、AND、name/id/annotation/tags、大小写不敏感、Unicode。
- 过滤：扩展名规范化、非可导入格式、文件夹子树（祖先）选择与总数一致性。
- 排序：相关度（旧版分值顺序）、最新、名称（CurrentCultureIgnoreCase）、分辨率、大小与稳定决胜。
- 统计：SourceItemCount / TotalCount / ImportableCount / ExtensionCounts。
- 不可变性：输入与结果均隔离、只读集合、并发只读查询。
- `WithUpdatedItem` / `TryWithUpdatedItem`：标签回读后的单条原子替换、计数与 facet 重算、无效输入 no-op。
- 压力烟测：10,000 条可导入素材 + 200 条其他活动素材 + 100 条应跳过行，与测试内独立 oracle 对照排序/分面并并行查询。

## 关键语义

- `SourceItemCount` 是原始输入行数；`TotalCount` 是活动且按 id 去重后的全部格式条数；
  `ImportableCount` 是其中可导入格式的条数；`SkippedItemCount = SourceItemCount - TotalCount`。
- `FacetCounts` 为每个快照文件夹给出计数（包括 0），祖先计入子树；`FacetTotal` 是选中
  文件夹过滤前的匹配总数。已识别文件夹被选中时 `TotalCount == FacetCounts[folderId]`；
  文件夹为 null/空/未知时等同于全部文件夹，`TotalCount == FacetTotal`。
- 排序是旧版行为的纯数据复刻：`RelevanceOrNewest` 有搜索词时使用“整段 Trim 后搜索文本”
  打分（不是逐词打分），分值 名称完全匹配 0、名称前缀 1、名称包含 2、id 完全匹配 0、
  标签命中 3、备注命中 4、其余 5；再按 lastModified 降序、名称、id 决胜。
- `name` 沿用旧版 `name ?? string.Empty`（不 Trim）；`ext` 为 Trim、去前导点、小写。
  可导入格式集合与原 `EagleTextureImporter` 一致（16 种）。
- 所有返回给调用方的 `EagleItem` 都是防御性拷贝；`WithUpdatedItem` 产生新快照，旧快照、
  旧结果、库身份、文件夹树与未改条目保持原样。
