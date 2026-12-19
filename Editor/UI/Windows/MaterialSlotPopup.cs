using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Yedan.EagleTexturePicker
{
    internal static class MaterialSlotPlacement
    {
        public static Rect Place(Rect iconScreenRect, Vector2 popupSize, Rect screenBounds)
        {
            float x = iconScreenRect.xMax - popupSize.x;
            if (x < screenBounds.xMin)
                x = iconScreenRect.xMin;
            x = Mathf.Clamp(x, screenBounds.xMin, Mathf.Max(screenBounds.xMin, screenBounds.xMax - popupSize.x));
            float y = iconScreenRect.yMax + 3f;
            if (y + popupSize.y > screenBounds.yMax)
                y = iconScreenRect.yMin - popupSize.y - 3f;
            y = Mathf.Clamp(y, screenBounds.yMin, Mathf.Max(screenBounds.yMin, screenBounds.yMax - popupSize.y));
            return new Rect(x, y, popupSize.x, popupSize.y);
        }
    }

    internal sealed class MaterialSlotPopupContent : PopupWindowContent
    {
        private const float Width = 308f;
        private const float RowHeight = 52f;
        private readonly UnityEngine.Object[] _materials;
        private readonly List<MaterialHeaderCandidate> _candidates;
        private readonly string _notice;
        private readonly Rect _anchorScreen;
        private int _selected;
        private GUIStyle _labelStyle, _headerStyle, _mutedStyle, _rowSubStyle;

        public MaterialSlotPopupContent(
            UnityEngine.Object[] materials, List<MaterialHeaderCandidate> candidates, string notice,
            Rect anchorScreen = default(Rect))
        {
            _materials = materials ?? new UnityEngine.Object[0];
            _candidates = candidates ?? new List<MaterialHeaderCandidate>();
            _notice = notice ?? string.Empty;
            _anchorScreen = anchorScreen;
            _selected = _candidates.Count > 0 ? 0 : -1;
        }

        public override Vector2 GetWindowSize()
        {
            float height = 32f + Mathf.Max(1, _candidates.Count) * RowHeight +
                           (string.IsNullOrEmpty(_notice) ? 0f : 34f) + 10f;
            return new Vector2(Width, Mathf.Clamp(height, 94f, 520f));
        }

        private static Color Hex(int rgb)
        {
            return new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f,
                (rgb & 255) / 255f, 1f);
        }

        public override void OnGUI(Rect rect)
        {
            Event evt = Event.current;
            if (evt != null && evt.type == EventType.KeyDown)
            {
                if (evt.keyCode == KeyCode.Escape)
                {
                    evt.Use();
                    Close();
                    return;
                }
                if (_candidates.Count > 0 && (evt.keyCode == KeyCode.DownArrow || evt.keyCode == KeyCode.UpArrow))
                {
                    _selected = (_selected + (evt.keyCode == KeyCode.DownArrow ? 1 : _candidates.Count - 1)) % _candidates.Count;
                    evt.Use();
                }
                else if (_candidates.Count > 0 && (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter))
                {
                    evt.Use();
                    Choose(_selected);
                    return;
                }
            }
            EditorGUI.DrawRect(rect, Hex(0x25272B));
            if (_labelStyle == null)
            {
                _labelStyle = new GUIStyle { alignment = TextAnchor.MiddleLeft, fontSize = 12 };
                _labelStyle.normal.textColor = Hex(0xE1E3E5);
                _rowSubStyle = new GUIStyle { alignment = TextAnchor.MiddleLeft, fontSize = 11, clipping = TextClipping.Clip };
                _rowSubStyle.normal.textColor = Hex(0x9EA2A8);
                _headerStyle = new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleLeft, fontSize = 11 };
                _headerStyle.normal.textColor = Hex(0x96999F);
                _mutedStyle = new GUIStyle { alignment = TextAnchor.MiddleLeft, fontSize = 11, wordWrap = true };
                _mutedStyle.normal.textColor = Hex(0x96999F);
            }
            float y = rect.y + 5f;
            GUI.Label(new Rect(rect.x + 8f, y, Width - 16f, 22f), "材质贴图槽位", _headerStyle);
            y += 24f;
            if (_candidates.Count == 0)
            {
                GUI.Label(new Rect(rect.x + 8f, y + 2f, Width - 16f, 52f), _notice, _mutedStyle);
                return;
            }
            for (int i = 0; i < _candidates.Count; i++)
            {
                Rect row = new Rect(rect.x + 3f, y + i * RowHeight, Width - 6f, RowHeight);
                bool hover = evt != null && row.Contains(evt.mousePosition);
                if (hover)
                    _selected = i;
                if (_selected == i)
                    EditorGUI.DrawRect(row, Hex(0x34373C));
                MaterialHeaderCandidate candidate = _candidates[i];
                Rect thumb = new Rect(row.x + 7f, row.y + 8f, 34f, 34f);
                EditorGUI.DrawRect(thumb, Hex(0x191A1C));
                Texture preview = candidate.currentTexture != null
                    ? (Texture)AssetPreview.GetAssetPreview(candidate.currentTexture) ?? candidate.currentTexture
                    : null;
                if (preview != null)
                    GUI.DrawTexture(thumb, preview, ScaleMode.ScaleToFit, true);
                else
                    GUI.Label(thumb, new GUIContent("—", "当前槽位未设置纹理"), _mutedStyle);

                string title = string.IsNullOrEmpty(candidate.friendlyName)
                    ? candidate.baseLabel : candidate.friendlyName;
                if (string.IsNullOrEmpty(title))
                    title = candidate.propertyName;
                GUI.Label(new Rect(row.x + 48f, row.y + 5f, row.width - 94f, 20f),
                    new GUIContent(title, candidate.propertyName + " · 点击后进入纹理选型与试贴"), _labelStyle);
                GUI.Label(new Rect(row.x + row.width - 48f, row.y + 5f, 43f, 20f),
                    new GUIContent("进入 ›"), _rowSubStyle);
                string current = "当前：" + (string.IsNullOrEmpty(candidate.currentTextureName)
                    ? "未设置" : candidate.currentTextureName) +
                    (string.IsNullOrEmpty(candidate.currentTextureDimensions) ? string.Empty : candidate.currentTextureDimensions);
                if (candidate.currentTextureUnsupported)
                    current += " · 不兼容 Texture2D 试贴";
                GUI.Label(new Rect(row.x + 48f, row.y + 25f, row.width - 56f, 18f),
                    new GUIContent(current, current), _rowSubStyle);
                if (evt != null && evt.type == EventType.MouseDown && evt.button == 0 && row.Contains(evt.mousePosition))
                {
                    evt.Use();
                    Choose(i);
                    return;
                }
            }
            if (!string.IsNullOrEmpty(_notice))
                GUI.Label(new Rect(rect.x + 8f, y + _candidates.Count * RowHeight + 2f, Width - 16f, 30f),
                    _notice, _mutedStyle);
        }

        private void Choose(int index)
        {
            if (index < 0 || index >= _candidates.Count)
                return;
            MaterialHeaderCandidate chosen = _candidates[index];
            UnityEngine.Object[] materials = (UnityEngine.Object[])_materials.Clone();
            Close();
            // Validation and binding happen only for the confirmed leaf. Cancel,
            // hover and Escape never open a window or change the current target.
            EagleTexturePickerInspectorEntry.ChooseMaterialHeaderCandidate(materials, chosen, _anchorScreen);
        }

        private void Close()
        {
            if (editorWindow != null)
                editorWindow.Close();
        }
    }

    internal static class MaterialSlotPopup
    {
        public static void Show(
            UnityEngine.Object[] materials, List<MaterialHeaderCandidate> candidates,
            Rect iconScreenRect, string notice = null)
        {
            if (iconScreenRect.width <= 0f || iconScreenRect.height <= 0f ||
                float.IsNaN(iconScreenRect.x) || float.IsNaN(iconScreenRect.y))
            {
                Debug.LogWarning("[EAGLE 纹理工作台] 材质槽位入口没有可用的真实屏幕锚点，未打开弹窗。");
                return;
            }
            var content = new MaterialSlotPopupContent(materials, candidates, notice, iconScreenRect);
            // Use the real header button rect converted with GUIUtility.GUIToScreenRect.
            // Unity owns dropdown below/flip/positioning; no synthetic 1px rect or
            // fixed monitor-coordinate approximation.
            PopupWindow.Show(iconScreenRect, content);
        }
    }
}
