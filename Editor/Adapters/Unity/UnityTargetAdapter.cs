using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using UnityEditor;
using UnityEngine;

namespace Yedan.EagleTexturePicker
{
    internal sealed class UnityTargetBinding
    {
        public TargetSnapshot snapshot;
        public UnityEngine.Object[] objects;
    }

    internal sealed class TargetApplyOutcome
    {
        public bool success;
        public int appliedCount;
        public string error;
    }

    internal static class UnityTargetAdapter
    {
        private static long s_RevisionCounter = DateTime.UtcNow.Ticks;

        public static UnityTargetBinding CreateSerializedBinding(
            UnityEngine.Object[] targets, string propertyPath, string label)
        {
            if (targets == null || targets.Length == 0)
                throw new ArgumentException("没有可用的纹理字段目标。", nameof(targets));
            if (string.IsNullOrEmpty(propertyPath))
                throw new ArgumentException("没有提供纹理字段路径。", nameof(propertyPath));

            return new UnityTargetBinding
            {
                snapshot = CreateSnapshot(
                    PickerTargetKind.SerializedProperty, propertyPath, null, targets, label),
                objects = (UnityEngine.Object[])targets.Clone()
            };
        }

        public static UnityTargetBinding CreateMaterialBinding(
            UnityEngine.Object[] materials, string propertyName, string label)
        {
            if (materials == null || materials.Length == 0)
                throw new ArgumentException("没有可用的材质目标。", nameof(materials));
            if (string.IsNullOrEmpty(propertyName))
                throw new ArgumentException("没有提供材质纹理属性名。", nameof(propertyName));

            return new UnityTargetBinding
            {
                snapshot = CreateSnapshot(
                    PickerTargetKind.MaterialProperty, null, propertyName, materials, label),
                objects = (UnityEngine.Object[])materials.Clone()
            };
        }

        private static TargetSnapshot CreateSnapshot(
            PickerTargetKind kind, string propertyPath, string materialPropertyName,
            UnityEngine.Object[] targets, string label)
        {
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string projectName = Path.GetFileName(projectRoot);
            var names = new List<string>();
            for (int i = 0; i < targets.Length; i++)
            {
                UnityEngine.Object target = targets[i];
                names.Add(target != null ? target.name : "（已失效对象）");
            }
            string objectSummary = targets.Length == 1
                ? names[0]
                : targets.Length + " 个对象";
            string fieldDisplay = kind == PickerTargetKind.MaterialProperty
                ? materialPropertyName
                : propertyPath;

            return new TargetSnapshot
            {
                sessionId = Guid.NewGuid().ToString("N"),
                revision = Interlocked.Increment(ref s_RevisionCounter),
                projectKey = PickerPathRules.ComputeProjectKey(Application.dataPath),
                projectName = projectName,
                kind = kind,
                propertyPath = propertyPath ?? string.Empty,
                materialPropertyName = materialPropertyName ?? string.Empty,
                label = label ?? objectSummary + " · " + fieldDisplay,
                objectSummary = objectSummary,
                fieldDisplay = fieldDisplay,
                objectNames = names.ToArray()
            };
        }

        public static string Validate(TargetSnapshot snapshot, UnityEngine.Object[] targets)
        {
            if (snapshot == null || snapshot.kind == PickerTargetKind.None)
                return "没有可写入的目标。";
            if (targets == null || targets.Length == 0)
                return "目标对象已不存在，请重新从字段入口绑定。";

            if (snapshot.kind == PickerTargetKind.MaterialProperty)
            {
                for (int i = 0; i < targets.Length; i++)
                {
                    var material = targets[i] as Material;
                    if (material == null)
                        return "目标 “" + DescribeObject(targets[i], i) + "” 已不是材质。";
                    string error = ValidateMaterialProperty(material, snapshot.materialPropertyName);
                    if (error != null)
                        return "材质 “" + DescribeObject(material, i) + "” 不可写入：" + error;
                }
                return null;
            }

            if (string.IsNullOrEmpty(snapshot.propertyPath))
                return "目标字段路径为空，请重新从字段入口绑定。";
            for (int i = 0; i < targets.Length; i++)
            {
                UnityEngine.Object target = targets[i];
                string name = DescribeObject(target, i);
                if (target == null)
                    return "目标对象已删除：" + name + "。";
                SerializedObject serialized = null;
                try
                {
                    serialized = new SerializedObject(target);
                    serialized.Update();
                    SerializedProperty property = serialized.FindProperty(snapshot.propertyPath);
                    if (property == null)
                        return "对象 “" + name + "” 已不存在纹理字段 “" + snapshot.propertyPath + "”。";
                    if (property.propertyType != SerializedPropertyType.ObjectReference ||
                        !property.editable || !IsTextureCompatibleSerializedType(property.type))
                    {
                        return "对象 “" + name + "” 的字段 “" + snapshot.propertyPath +
                               "” 已不是可写的纹理对象引用。";
                    }
                }
                catch (Exception exception)
                {
                    return "无法读取对象 “" + name + "”：" + exception.Message;
                }
            }
            return null;
        }

        public static TargetApplyOutcome Apply(
            TargetSnapshot snapshot, UnityEngine.Object[] targets, Texture2D texture)
        {
            var outcome = new TargetApplyOutcome();
            if (texture == null)
            {
                outcome.error = "没有可应用的纹理。";
                return outcome;
            }
            string validationError = Validate(snapshot, targets);
            if (validationError != null)
            {
                outcome.error = validationError + " 本次未写入任何目标。";
                return outcome;
            }

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("EAGLE 纹理选择");
            var originalValues = new UnityEngine.Object[targets.Length];
            for (int i = 0; i < targets.Length; i++)
                originalValues[i] = ReadCurrentValue(snapshot, targets[i]);
            bool appliedAnything = false;
            try
            {
                if (snapshot.kind == PickerTargetKind.MaterialProperty)
                {
                    for (int i = 0; i < targets.Length; i++)
                    {
                        var material = (Material)targets[i];
                        Undo.RegisterCompleteObjectUndo(material, "EAGLE 纹理选择");
                        material.SetTexture(snapshot.materialPropertyName, texture);
                        EditorUtility.SetDirty(material);
                        appliedAnything = true;
                        if (!ReferenceEquals(material.GetTexture(snapshot.materialPropertyName), texture))
                            throw new InvalidOperationException("材质 “" + material.name + "” 回读不一致。");
                        outcome.appliedCount++;
                    }
                }
                else
                {
                    for (int i = 0; i < targets.Length; i++)
                    {
                        UnityEngine.Object target = targets[i];
                        Undo.RegisterCompleteObjectUndo(target, "EAGLE 纹理选择");
                        var serialized = new SerializedObject(target);
                        serialized.Update();
                        SerializedProperty property = serialized.FindProperty(snapshot.propertyPath);
                        if (property == null)
                            throw new InvalidOperationException("对象 “" + target.name + "” 的字段在写入前失效。");
                        property.objectReferenceValue = texture;
                        // A false return only means there was no pending change to
                        // apply (for example when the field already references this
                        // texture). The readback below is the actual success check.
                        serialized.ApplyModifiedProperties();
                        EditorUtility.SetDirty(target);
                        appliedAnything = true;
                        if (!VerifySerializedReadback(target, snapshot.propertyPath, texture))
                            throw new InvalidOperationException("对象 “" + target.name + "” 回读的纹理不一致。");
                        outcome.appliedCount++;
                    }
                }

                Undo.CollapseUndoOperations(undoGroup);
                outcome.success = true;
                return outcome;
            }
            catch (Exception exception)
            {
                outcome.success = false;
                outcome.error = "写入目标失败：" + exception.Message;
                // Only undo the private group created above. If the editor cannot
                // roll it back, report that uncertainty instead of claiming success.
                if (appliedAnything)
                {
                    try
                    {
                        // Before collapsing, every target has its own undo entry.
                        // Merge them into the same group so a single PerformUndo
                        // reverts the complete attempt.
                        Undo.CollapseUndoOperations(undoGroup);
                        Undo.PerformUndo();
                        bool allRestored = true;
                        for (int i = 0; i < targets.Length; i++)
                        {
                            if (!ReferenceEquals(ReadCurrentValue(snapshot, targets[i]), originalValues[i]))
                                allRestored = false;
                        }
                        if (allRestored)
                        {
                            outcome.appliedCount = 0;
                            outcome.error += " 已合并并撤销本次 Undo 组，回读确认全部目标恢复原值。";
                        }
                        else
                        {
                            outcome.error += " 已尝试撤销本次 Undo 组，但回读发现部分目标未恢复，请手动检查。";
                        }
                    }
                    catch (Exception rollbackException)
                    {
                        outcome.error += " 自动撤销失败：" + rollbackException.Message;
                    }
                }
                return outcome;
            }
        }

        private static UnityEngine.Object ReadCurrentValue(
            TargetSnapshot snapshot, UnityEngine.Object target)
        {
            if (snapshot.kind == PickerTargetKind.MaterialProperty)
            {
                var material = target as Material;
                return material != null ? material.GetTexture(snapshot.materialPropertyName) : null;
            }
            if (target == null)
                return null;
            var serialized = new SerializedObject(target);
            serialized.Update();
            SerializedProperty property = serialized.FindProperty(snapshot.propertyPath);
            return property != null ? property.objectReferenceValue : null;
        }

        public static void SelectImportedAsset(Texture2D texture)
        {
            if (texture == null)
                return;
            Selection.activeObject = texture;
            EditorGUIUtility.PingObject(texture);
        }

        private static bool VerifySerializedReadback(
            UnityEngine.Object target, string propertyPath, Texture2D expected)
        {
            var serialized = new SerializedObject(target);
            serialized.Update();
            SerializedProperty property = serialized.FindProperty(propertyPath);
            return property != null &&
                   ReferenceEquals(property.objectReferenceValue, expected);
        }

        private static string ValidateMaterialProperty(Material material, string propertyName)
        {
            if (string.IsNullOrEmpty(propertyName))
                return "材质属性名为空。";
            Shader shader = material.shader;
            if (shader == null)
                return "Shader 已丢失。";
            if (!material.HasProperty(propertyName))
                return "纹理属性 “" + propertyName + "” 已不存在（Shader 可能已更改）。";
            int count = ShaderUtil.GetPropertyCount(shader);
            for (int i = 0; i < count; i++)
            {
                if (!string.Equals(
                        ShaderUtil.GetPropertyName(shader, i), propertyName, StringComparison.Ordinal))
                    continue;
                if (ShaderUtil.GetPropertyType(shader, i) != ShaderUtil.ShaderPropertyType.TexEnv)
                    return "属性 “" + propertyName + "” 已不是纹理属性。";
                return null;
            }
            return "无法在 Shader 中确认纹理属性 “" + propertyName + "”。";
        }

        private static string DescribeObject(UnityEngine.Object target, int index)
        {
            return target != null ? target.name : "对象 " + (index + 1);
        }

        internal static bool IsTextureCompatibleSerializedType(string serializedType)
        {
            if (string.IsNullOrEmpty(serializedType))
                return false;
            if (serializedType.IndexOf("Texture", StringComparison.OrdinalIgnoreCase) < 0)
                return false;
            string[] unsupported =
            {
                "RenderTexture", "CustomRenderTexture", "Cubemap", "Texture3D",
                "Texture2DArray", "TextureCube", "TextureCubeArray"
            };
            for (int i = 0; i < unsupported.Length; i++)
            {
                if (serializedType.IndexOf(unsupported[i], StringComparison.OrdinalIgnoreCase) >= 0)
                    return false;
            }
            return true;
        }
    }
}
