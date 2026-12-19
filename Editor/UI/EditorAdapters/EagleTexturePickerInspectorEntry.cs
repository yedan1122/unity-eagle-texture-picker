using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Yedan.EagleTexturePicker
{
    [InitializeOnLoad]
    internal static class EagleTexturePickerInspectorEntry
    {
        private const string HeaderButtonText = "EAGLE 贴图";
        private static readonly GUIContent HeaderButtonContent =
            new GUIContent(HeaderButtonText, "从 EAGLE 素材库选择纹理。");
        private static bool _headerAdapterActive;

        private sealed class Candidate
        {
            public string label;
            public bool isMaterialProperty;
            public string propertyName;
            public string propertyPath;
        }

        static EagleTexturePickerInspectorEntry()
        {
            Editor.finishedDefaultHeaderGUI -= DrawHeaderButton;
            Editor.finishedDefaultHeaderGUI += DrawHeaderButton;
            MaterialHeaderEntryAdapter.ScheduleInitialize();
        }

        internal static void SetHeaderAdapterActive(bool active)
        {
            _headerAdapterActive = active;
        }

        private static void DrawHeaderButton(Editor editor)
        {
            if (editor == null || editor.target == null || !CanHaveTextureFields(editor.targets))
                return;
            // Suppress the legacy extra row only for the exact target coverage
            // claimed by the candidate: non-empty all-Material arrays. Other
            // Editor targets (Component, ScriptableObject and mixed rows) keep
            // their existing EAGLE entry.
            if (!ShouldShowLegacyHeaderRow(_headerAdapterActive, editor.targets))
                return;

            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                if (GUILayout.Button(HeaderButtonContent, EditorStyles.miniButton, GUILayout.Width(86f)))
                    OpenForTargets(editor.targets);
            }
        }

        private static bool CanHaveTextureFields(UnityEngine.Object[] targets)
        {
            if (targets == null)
                return false;
            for (int i = 0; i < targets.Length; i++)
            {
                UnityEngine.Object target = targets[i];
                if (target == null || target is GameObject)
                    continue;
                if (target is Material || target is Component || target is ScriptableObject)
                    return true;
            }
            return false;
        }

        internal static bool ShouldShowLegacyHeaderRow(bool adapterActive, UnityEngine.Object[] targets)
        {
            if (!adapterActive)
                return true;
            // Keep the legacy row for every editor target set that the
            // Material-only candidate does not cover. This preserves Component
            // and ScriptableObject Inspector entry points.
            return !MaterialHeaderEntryAdapter.IsMaterialTargetArray(targets);
        }

        internal static void OpenMaterialHeaderChooser(UnityEngine.Object[] targets, Rect anchor)
        {
            if (targets == null || targets.Length == 0)
                return;
            string failure;
            List<MaterialHeaderCandidate> candidates =
                MaterialHeaderEntryAdapter.CollectMaterialCandidates(targets, out failure);
            if (candidates.Count == 0)
            {
                MaterialSlotPopup.Show(targets, candidates, anchor, failure);
                return;
            }
            if (candidates.Count == 1)
            {
                ChooseMaterialHeaderCandidate(targets, candidates[0], anchor);
                return;
            }
            // Slot selection is its own anchored Inspector popup. The main
            // workbench is neither opened nor focused until a valid slot is
            // confirmed by ChooseMaterialHeaderCandidate below.
            MaterialSlotPopup.Show(targets, candidates, anchor);
        }

        internal static void ChooseMaterialHeaderCandidate(
            UnityEngine.Object[] materials, MaterialHeaderCandidate candidate, Rect anchorScreen = default(Rect))
        {
            if (materials == null || materials.Length == 0 || candidate == null ||
                string.IsNullOrEmpty(candidate.propertyName))
                return;
            string failure;
            UnityTargetBinding binding = MaterialHeaderEntryAdapter.CreateMaterialHeaderBinding(
                materials, candidate, out failure);
            if (binding == null)
            {
                MaterialSlotPopup.Show(materials, new List<MaterialHeaderCandidate>(), anchorScreen, failure);
                return;
            }
            EagleTexturePickerWindow.OpenForMaterialHeaderBinding(binding);
        }

        private static void OpenForTargets(UnityEngine.Object[] targets)
        {
            if (targets == null || targets.Length == 0)
                return;

            List<Candidate> candidates = CollectCandidates(targets);
            if (candidates.Count == 0)
            {
                EagleTexturePickerWindow.OpenWindow();
                return;
            }

            if (candidates.Count == 1)
            {
                Choose(targets, candidates[0]);
                return;
            }

            var menu = new GenericMenu();
            for (int i = 0; i < candidates.Count; i++)
            {
                Candidate candidate = candidates[i];
                menu.AddItem(new GUIContent(EscapeMenuLabel(candidate.label)), false,
                    () => Choose(targets, candidate));
            }
            menu.ShowAsContext();
        }

        private static string EscapeMenuLabel(string label)
        {
            return (label ?? string.Empty).Replace("/", "／");
        }

        private static void Choose(UnityEngine.Object[] targets, Candidate candidate)
        {
            UnityEngine.Object[] effectiveTargets = targets;
            if (candidate.isMaterialProperty)
            {
                var materials = new List<UnityEngine.Object>();
                for (int i = 0; i < targets.Length; i++)
                {
                    var material = targets[i] as Material;
                    if (material != null && material.HasProperty(candidate.propertyName))
                        materials.Add(material);
                }
                if (materials.Count == 0)
                    return;
                effectiveTargets = materials.ToArray();
            }

            string owner = effectiveTargets.Length > 0 && effectiveTargets[0] != null
                ? effectiveTargets[0].name
                : "对象";
            string label = effectiveTargets.Length == 1
                ? owner + " · " + candidate.label
                : effectiveTargets.Length + " 个对象 · " + candidate.label;

            if (candidate.isMaterialProperty)
            {
                EagleTexturePickerWindow.OpenForMaterialProperty(
                    effectiveTargets, candidate.propertyName, label);
            }
            else
            {
                EagleTexturePickerWindow.OpenForTargets(effectiveTargets, candidate.propertyPath, label);
            }
        }

        private static List<Candidate> CollectCandidates(UnityEngine.Object[] targets)
        {
            bool allMaterials = true;
            for (int i = 0; i < targets.Length; i++)
            {
                if (!(targets[i] is Material))
                {
                    allMaterials = false;
                    break;
                }
            }

            return allMaterials ? CollectMaterialCandidates(targets) : CollectSerializedCandidates(targets);
        }

        private static List<Candidate> CollectMaterialCandidates(UnityEngine.Object[] targets)
        {
            var candidates = new List<Candidate>();
            var seen = new HashSet<string>(StringComparer.Ordinal);

            for (int t = 0; t < targets.Length; t++)
            {
                var material = targets[t] as Material;
                Shader shader = material != null ? material.shader : null;
                if (shader == null)
                    continue;

                int count = ShaderUtil.GetPropertyCount(shader);
                for (int i = 0; i < count; i++)
                {
                    if (ShaderUtil.GetPropertyType(shader, i) != ShaderUtil.ShaderPropertyType.TexEnv)
                        continue;
                    string propertyName = ShaderUtil.GetPropertyName(shader, i);
                    if (string.IsNullOrEmpty(propertyName) || !seen.Add(propertyName))
                        continue;

                    string description = ShaderUtil.GetPropertyDescription(shader, i);
                    string label = string.IsNullOrEmpty(description) || description == propertyName
                        ? propertyName
                        : description + " (" + propertyName + ")";
                    candidates.Add(new Candidate
                    {
                        label = label,
                        isMaterialProperty = true,
                        propertyName = propertyName
                    });
                }
            }

            return candidates;
        }

        private static List<Candidate> CollectSerializedCandidates(UnityEngine.Object[] targets)
        {
            var candidates = new List<Candidate>();
            if (targets == null || targets.Length == 0)
                return candidates;

            var serializedObject = new SerializedObject(targets);
            SerializedProperty property = serializedObject.GetIterator();
            while (property.NextVisible(true))
            {
                if (property.propertyType != SerializedPropertyType.ObjectReference)
                    continue;
                if (!property.editable || !UnityTargetAdapter.IsTextureCompatibleSerializedType(property.type))
                    continue;

                string displayName = string.IsNullOrEmpty(property.displayName)
                    ? property.name
                    : property.displayName;
                string path = property.propertyPath;
                string label = string.Equals(displayName, path, StringComparison.Ordinal)
                    ? path
                    : displayName + "  ·  " + path;
                candidates.Add(new Candidate
                {
                    label = label,
                    propertyPath = path
                });
            }

            return candidates;
        }

    }
}
