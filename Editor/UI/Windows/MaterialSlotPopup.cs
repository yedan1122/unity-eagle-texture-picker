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
        private const float Width = 260f;
        private const float RowHeight = 27f;
        private readonly UnityEngine.Object[] _materials;
        private readonly List<MaterialHeaderCandidate> _candidates;
        private readonly string _notice;
        private readonly Rect _anchorScreen;
        private int _selected;
        private GUIStyle _labelStyle, _headerStyle, _mutedStyle;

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
            float height = 34f + Mathf.Max(1, _candidates.Count) * RowHeight +
                           (string.IsNullOrEmpty(_notice) ? 0f : 34f) + 8f;
            return new Vector2(Width, Mathf.Clamp(height, 72f, 420f));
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
                _headerStyle = new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleLeft, fontSize = 11 };
                _headerStyle.normal.textColor = Hex(0x96999F);
                _mutedStyle = new GUIStyle { alignment = TextAnchor.MiddleLeft, fontSize = 11, wordWrap = true };
                _mutedStyle.normal.textColor = Hex(0x96999F);
            }
            float y = rect.y + 5f;
            GUI.Label(new Rect(rect.x + 8f, y, Width - 16f, 22f), "Eagle · 材质贴图槽位", _headerStyle);
            y += 25f;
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
                    EditorGUI.DrawRect(row, Hex(i == 0 ? 0x393C40 : 0x393C40));
                string label = _candidates[i].label;
                GUI.Label(new Rect(row.x + 7f, row.y, row.width - 12f, row.height),
                    new GUIContent(label, _candidates[i].propertyName + " · 点击后进入选图"), _labelStyle);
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
            var content = new MaterialSlotPopupContent(materials, candidates, notice, iconScreenRect);
            Vector2 size = content.GetWindowSize();
            Rect screen = new Rect(0f, 0f,
                Mathf.Max(1f, Screen.currentResolution.width),
                Mathf.Max(1f, Screen.currentResolution.height));
            Rect placed = MaterialSlotPlacement.Place(iconScreenRect, size, screen);
            // ShowAsDropDown positions below the activator; a 1px synthetic
            // activator at the computed top-left preserves right alignment/flip.
            PopupWindow.Show(new Rect(placed.x, placed.y - 2f, 1f, 1f), content);
        }
    }
}
