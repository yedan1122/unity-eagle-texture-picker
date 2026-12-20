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

    /// <summary>
    /// Machine-local memory for the free-floating material slot chooser. Only
    /// a user-dragged position is stored; the automatic anchor placement is
    /// never frozen. Restored positions are clamped back into a connected
    /// display's work area so unplugging/changing displays cannot strand it.
    /// </summary>
    internal static class MaterialSlotWindowPosition
    {
        public const string PositionXKey = "Yedan.EagleTexturePicker.MaterialSlotPopup.X";
        public const string PositionYKey = "Yedan.EagleTexturePicker.MaterialSlotPopup.Y";
        private const float MaxAbsPosition = 100000f;

        public static Rect MoveBy(Rect windowPosition, Vector2 delta)
        {
            return new Rect(
                windowPosition.x + delta.x,
                windowPosition.y + delta.y,
                windowPosition.width,
                windowPosition.height);
        }

        /// <summary>
        /// Maps the pointer to a new window position from an absolute grab
        /// offset captured on MouseDown. Recomputing from the last window
        /// position we actually applied (not Event.delta, which is reported
        /// relative to the moving window) avoids feedback between window
        /// motion and the next event's local mouse position.
        /// </summary>
        public static Rect FollowPointer(
            Rect appliedWindowPosition, Vector2 localMousePosition, Vector2 grabLocalOffset)
        {
            return new Rect(
                appliedWindowPosition.x + localMousePosition.x - grabLocalOffset.x,
                appliedWindowPosition.y + localMousePosition.y - grabLocalOffset.y,
                appliedWindowPosition.width,
                appliedWindowPosition.height);
        }

        public static Rect ClampInto(Rect window, Rect workArea)
        {
            float maxX = Mathf.Max(workArea.xMin, workArea.xMax - window.width);
            float maxY = Mathf.Max(workArea.yMin, workArea.yMax - window.height);
            return new Rect(
                Mathf.Clamp(window.x, workArea.xMin, maxX),
                Mathf.Clamp(window.y, workArea.yMin, maxY),
                window.width,
                window.height);
        }

        /// <summary>
        /// Reattaches a remembered top-left to the display it overlaps most.
        /// Completely off-screen/invalid coordinates return false so caller
        /// falls back to normal placement near the Inspector slot.
        /// </summary>
        public static bool TryReattach(
            Vector2 savedTopLeft, Vector2 size, Rect[] workAreas, out Rect placed)
        {
            placed = default(Rect);
            if (workAreas == null || workAreas.Length == 0 ||
                !IsFinite(savedTopLeft.x) || !IsFinite(savedTopLeft.y) ||
                !IsFinite(size.x) || !IsFinite(size.y) || size.x <= 0f || size.y <= 0f)
                return false;
            Rect window = new Rect(savedTopLeft.x, savedTopLeft.y, size.x, size.y);
            Rect best = default(Rect);
            float bestOverlap = 0f;
            for (int i = 0; i < workAreas.Length; i++)
            {
                Rect area = workAreas[i];
                if (area.width <= 0f || area.height <= 0f)
                    continue;
                float overlapW = Mathf.Min(window.xMax, area.xMax) - Mathf.Max(window.xMin, area.xMin);
                float overlapH = Mathf.Min(window.yMax, area.yMax) - Mathf.Max(window.yMin, area.yMin);
                if (overlapW <= 0f || overlapH <= 0f)
                    continue;
                float overlap = overlapW * overlapH;
                if (overlap > bestOverlap)
                {
                    bestOverlap = overlap;
                    best = area;
                }
            }
            if (bestOverlap <= 0f)
                return false;
            placed = ClampInto(window, best);
            return true;
        }

        public static Rect[] GetWorkAreas()
        {
            try
            {
                var layout = new List<DisplayInfo>();
                Screen.GetDisplayLayout(layout);
                var areas = new List<Rect>(layout.Count);
                for (int i = 0; i < layout.Count; i++)
                {
                    RectInt area = layout[i].workArea;
                    if (area.width > 0 && area.height > 0)
                        areas.Add(new Rect(area.x, area.y, area.width, area.height));
                }
                if (areas.Count > 0)
                    return areas.ToArray();
            }
            catch
            {
                // Some Editor/headless configurations do not expose a display
                // layout; fall back to the primary resolution below.
            }
            Resolution resolution = Screen.currentResolution;
            return new[]
            {
                new Rect(0f, 0f, Mathf.Max(1, resolution.width), Mathf.Max(1, resolution.height))
            };
        }

        public static bool TryLoad(out Vector2 position)
        {
            position = Vector2.zero;
            if (!EditorPrefs.HasKey(PositionXKey) || !EditorPrefs.HasKey(PositionYKey))
                return false;
            float x = EditorPrefs.GetFloat(PositionXKey, 0f);
            float y = EditorPrefs.GetFloat(PositionYKey, 0f);
            if (!IsFinite(x) || !IsFinite(y) ||
                Mathf.Abs(x) > MaxAbsPosition || Mathf.Abs(y) > MaxAbsPosition)
                return false;
            position = new Vector2(x, y);
            return true;
        }

        public static void Save(Vector2 topLeft)
        {
            if (!IsFinite(topLeft.x) || !IsFinite(topLeft.y) ||
                Mathf.Abs(topLeft.x) > MaxAbsPosition || Mathf.Abs(topLeft.y) > MaxAbsPosition)
                return;
            EditorPrefs.SetFloat(PositionXKey, topLeft.x);
            EditorPrefs.SetFloat(PositionYKey, topLeft.y);
        }

        public static void Forget()
        {
            EditorPrefs.DeleteKey(PositionXKey);
            EditorPrefs.DeleteKey(PositionYKey);
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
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
        private int _hover = -1;
        private bool _dragging;
        private bool _dragMoved;
        private bool _hasWindowTopLeft;
        private Vector2 _lastWindowTopLeft;
        private Vector2 _dragGrabLocalOffset;
        private Rect _dragAppliedWindowPosition;
        private GUIStyle _labelStyle, _labelActiveStyle, _headerStyle, _mutedStyle, _rowSubStyle, _rowSubActiveStyle, _enterStyle;
        private GUIStyle _dragStyle, _dragActiveStyle;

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

        public override void OnOpen()
        {
            EditorApplication.delayCall += ApplyInitialWindowPosition;
        }

        public override void OnClose()
        {
            EditorApplication.delayCall -= ApplyInitialWindowPosition;
            if (_dragMoved && _hasWindowTopLeft)
                MaterialSlotWindowPosition.Save(_lastWindowTopLeft);
        }

        private void ApplyInitialWindowPosition()
        {
            if (editorWindow == null)
                return;
            Rect current = editorWindow.position;
            if (current.width <= 0f || current.height <= 0f ||
                float.IsNaN(current.width) || float.IsNaN(current.height))
            {
                Vector2 desired = GetWindowSize();
                current = new Rect(current.x, current.y, desired.x, desired.y);
            }
            Vector2 size = new Vector2(current.width, current.height);
            Rect[] workAreas = MaterialSlotWindowPosition.GetWorkAreas();
            Rect target = current;
            Vector2 remembered;
            if (MaterialSlotWindowPosition.TryLoad(out remembered) &&
                MaterialSlotWindowPosition.TryReattach(remembered, size, workAreas, out target))
            {
                // Keep the remembered top-left, clamped on-screen by TryReattach.
            }
            else if (MaterialSlotWindowPosition.TryReattach(
                         new Vector2(current.x, current.y), size, workAreas, out Rect clamped))
            {
                target = clamped;
            }
            if (Mathf.Abs(target.x - current.x) > 0.01f ||
                Mathf.Abs(target.y - current.y) > 0.01f ||
                Mathf.Abs(target.width - current.width) > 0.01f ||
                Mathf.Abs(target.height - current.height) > 0.01f)
                editorWindow.position = target;
            _lastWindowTopLeft = new Vector2(target.x, target.y);
            _hasWindowTopLeft = true;
        }

        private static Color Hex(int rgb)
        {
            return new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f,
                (rgb & 255) / 255f, 1f);
        }

        public override void OnGUI(Rect rect)
        {
            Event evt = Event.current;
            Rect header = new Rect(rect.x, rect.y, Width, 29f);
            bool headerInteraction = false;
            if (evt != null && evt.type == EventType.MouseDown && evt.button == 0 &&
                header.Contains(evt.mousePosition) && editorWindow != null)
            {
                _dragging = true;
                _dragMoved = false;
                _dragAppliedWindowPosition = editorWindow.position;
                _dragGrabLocalOffset = evt.mousePosition;
                headerInteraction = true;
                evt.Use();
            }
            else if (_dragging && evt != null && (evt.type == EventType.MouseDrag || evt.type == EventType.MouseUp))
            {
                headerInteraction = true;
                if (evt.type == EventType.MouseDrag && editorWindow != null)
                {
                    Rect moved = MaterialSlotWindowPosition.FollowPointer(
                        _dragAppliedWindowPosition, evt.mousePosition, _dragGrabLocalOffset);
                    if (moved.x != _dragAppliedWindowPosition.x ||
                        moved.y != _dragAppliedWindowPosition.y)
                    {
                        // Position is the only thing touched during drag; no
                        // extra Repaint and no row/AssetPreview work below.
                        editorWindow.position = moved;
                        _dragAppliedWindowPosition = moved;
                        _lastWindowTopLeft = new Vector2(moved.x, moved.y);
                        _hasWindowTopLeft = true;
                        _dragMoved = true;
                    }
                }
                else if (evt.type == EventType.MouseUp)
                {
                    _dragging = false;
                    if (_dragMoved && _hasWindowTopLeft)
                        MaterialSlotWindowPosition.Save(_lastWindowTopLeft);
                    editorWindow?.Repaint();
                }
                evt.Use();
            }
            // Do not run candidate row drawing / AssetPreview lookups again
            // while the pointer is dragging or releasing the header.
            if (headerInteraction)
                return;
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
                    _hover = -1;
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
                _labelActiveStyle = new GUIStyle(_labelStyle);
                _labelActiveStyle.normal.textColor = Hex(0xFFFFFF);
                _rowSubStyle = new GUIStyle { alignment = TextAnchor.MiddleLeft, fontSize = 11, clipping = TextClipping.Clip };
                _rowSubStyle.normal.textColor = Hex(0x9EA2A8);
                _rowSubActiveStyle = new GUIStyle(_rowSubStyle);
                _rowSubActiveStyle.normal.textColor = Hex(0xC9CCD2);
                _enterStyle = new GUIStyle(_rowSubStyle) { alignment = TextAnchor.MiddleRight };
                _enterStyle.normal.textColor = Hex(0x8E949D);
                _dragStyle = new GUIStyle(_rowSubStyle) { alignment = TextAnchor.MiddleRight, fontSize = 10 };
                _dragStyle.normal.textColor = Hex(0x7E858F);
                _dragActiveStyle = new GUIStyle(_dragStyle);
                _dragActiveStyle.normal.textColor = Hex(0x5B9BEA);
                _headerStyle = new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleLeft, fontSize = 11 };
                _headerStyle.normal.textColor = Hex(0x96999F);
                _mutedStyle = new GUIStyle { alignment = TextAnchor.MiddleLeft, fontSize = 11, wordWrap = true };
                _mutedStyle.normal.textColor = Hex(0x96999F);
            }
            float y = rect.y + 5f;
            bool headerHover = evt != null && header.Contains(evt.mousePosition);
            EditorGUIUtility.AddCursorRect(header, MouseCursor.MoveArrow);
            GUI.Label(new Rect(rect.x + 8f, y, Width - 82f, 22f),
                new GUIContent("材质贴图槽位", "按住标题栏拖动窗口，位置会自动记住"), _headerStyle);
            GUI.Label(new Rect(rect.x + Width - 58f, y - 1f, 34f, 20f),
                new GUIContent("拖动", "按住标题栏拖动窗口，位置会自动记住"),
                _dragging || headerHover ? _dragActiveStyle : _dragStyle);
            Color gripColor = _dragging || headerHover ? Hex(0x5B9BEA) : Hex(0x7E858F);
            for (int gx = 0; gx < 2; gx++)
            {
                for (int gy = 0; gy < 3; gy++)
                    EditorGUI.DrawRect(new Rect(rect.x + Width - 19f + gx * 4f, y + 6f + gy * 4f, 2f, 2f), gripColor);
            }
            y += 24f;
            if (_candidates.Count == 0)
            {
                GUI.Label(new Rect(rect.x + 8f, y + 2f, Width - 16f, 52f), _notice, _mutedStyle);
                return;
            }
            int hoverIndex = -1;
            for (int i = 0; i < _candidates.Count; i++)
            {
                Rect probe = new Rect(rect.x + 3f, y + i * RowHeight, Width - 6f, RowHeight);
                if (evt != null && probe.Contains(evt.mousePosition))
                {
                    hoverIndex = i;
                    break;
                }
            }
            if (hoverIndex != _hover)
            {
                _hover = hoverIndex;
                if (_hover >= 0)
                    _selected = _hover;
                if (editorWindow != null)
                    editorWindow.Repaint();
            }
            for (int i = 0; i < _candidates.Count; i++)
            {
                Rect row = new Rect(rect.x + 3f, y + i * RowHeight, Width - 6f, RowHeight);
                bool hovered = i == _hover;
                bool active = hovered || _selected == i;
                // Hover is the stronger immediate feedback; keyboard/default
                // selection uses a quieter but still explicit blue rail. A hand
                // cursor tells the user the whole row is a clickable leaf.
                EditorGUI.DrawRect(row, Hex(hovered ? 0x3D444E : (_selected == i ? 0x30343B : 0x25272B)));
                if (hovered || _selected == i)
                    EditorGUI.DrawRect(new Rect(row.x, row.y + 4f, 3f, row.height - 8f),
                        Hex(hovered ? 0x3297FF : 0x5B8BC0));
                EditorGUI.DrawRect(new Rect(row.x + 8f, row.yMax - 1f, row.width - 16f, 1f), Hex(0x31343A));
                EditorGUIUtility.AddCursorRect(row, MouseCursor.Link);
                MaterialHeaderCandidate candidate = _candidates[i];
                Rect thumb = new Rect(row.x + 7f, row.y + 8f, 34f, 34f);
                EditorGUI.DrawRect(thumb, Hex(0x191A1C));
                EditorGUI.DrawRect(new Rect(thumb.x - 1f, thumb.y - 1f, thumb.width + 2f, thumb.height + 2f),
                    Hex(hovered ? 0x5B9BEA : 0x30343A));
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
                    new GUIContent(title, candidate.propertyName + " · 点击后进入纹理选型与试贴"),
                    active ? _labelActiveStyle : _labelStyle);
                GUI.Label(new Rect(row.x + row.width - 48f, row.y + 5f, 43f, 20f),
                    new GUIContent(hovered ? "进入 →" : "进入 ›"), hovered ? _enterStyle : _rowSubStyle);
                string current = "当前：" + (string.IsNullOrEmpty(candidate.currentTextureName)
                    ? "未设置" : candidate.currentTextureName) +
                    (string.IsNullOrEmpty(candidate.currentTextureDimensions) ? string.Empty : candidate.currentTextureDimensions);
                if (candidate.currentTextureUnsupported)
                    current += " · 不兼容 Texture2D 试贴";
                GUI.Label(new Rect(row.x + 48f, row.y + 25f, row.width - 56f, 18f),
                    new GUIContent(current, current), active ? _rowSubActiveStyle : _rowSubStyle);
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
