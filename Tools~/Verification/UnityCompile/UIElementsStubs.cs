using System;
using System.Collections.Generic;
using UnityEngine;

namespace UnityEngine.UIElements
{
    public enum PickingMode { Position, Ignore }
    public struct StyleBackground
    {
        public StyleBackground(UnityEngine.Texture2D texture) { }
    }
    public struct StyleColor
    {
        public UnityEngine.Color32 color;
        public StyleColor(UnityEngine.Color32 color) { this.color = color; }
        public UnityEngine.Color32 value { get { return color; } }
    }

    public class StyleSheet : UnityEngine.Object { }
    public enum DisplayStyle { Flex = 0, None = 1 }
    public enum Position { Relative = 0, Absolute = 1 }
    public enum FlexDirection { Column = 0, ColumnReverse = 1, Row = 2, RowReverse = 3 }
    public enum Wrap { NoWrap = 0, Wrap = 1, WrapReverse = 2 }
    public enum Align { Auto = 0, FlexStart = 1, Center = 2, FlexEnd = 3, Stretch = 4 }
    public enum Justify { FlexStart = 0, Center = 1, FlexEnd = 2, SpaceBetween = 3, SpaceAround = 4 }
    public enum WhiteSpace { Normal = 0, NoWrap = 1 }
    public enum ScrollerVisibility { Hidden = 0, Auto = 1, AlwaysVisible = 2 }
    public enum ScrollViewMode { Vertical = 0, Horizontal = 1, VerticalAndHorizontal = 2 }
    public enum StyleKeyword { Undefined = 0, Null = 1, Auto = 2, None = 3 }
    public enum TrickleDown { NoTrickleDown = 0, TrickleDown = 1 }

    public struct Length
    {
        public float value;
        public static Length Percent(float value) { return new Length { value = value }; }
        public static implicit operator Length(float value) { return new Length { value = value }; }
    }

    public struct StyleLength
    {
        public Length length;
        public StyleKeyword keyword;
        public Length value { get { return length; } set { length = value; } }
        public StyleLength(Length length) { this.length = length; keyword = StyleKeyword.Undefined; }
        public StyleLength(StyleKeyword keyword) { length = default(Length); this.keyword = keyword; }
        public static implicit operator StyleLength(float value) { return new StyleLength((Length)value); }
        public static implicit operator StyleLength(Length value) { return new StyleLength(value); }
        public static implicit operator StyleLength(StyleKeyword value) { return new StyleLength(value); }
    }

    public struct StyleFloat
    {
        public float value;
        public StyleFloat(float value) { this.value = value; }
        public static implicit operator StyleFloat(float value) { return new StyleFloat(value); }
    }

    public struct StyleEnum<T> where T : struct, IConvertible
    {
        public T value;
        public StyleEnum(T value) { this.value = value; }
        public static implicit operator StyleEnum<T>(T value) { return new StyleEnum<T>(value); }
    }

    public sealed class InlineStyle
    {
        public StyleFloat borderLeftWidth;
        public StyleFloat borderRightWidth;
        public StyleFloat borderTopWidth;
        public StyleFloat borderBottomWidth;
        public StyleBackground backgroundImage;
        public StyleColor backgroundColor;
        public StyleColor borderTopColor;
        public StyleColor borderBottomColor;
        public StyleColor borderLeftColor;
        public StyleLength borderBottomLeftRadius;
        public StyleEnum<DisplayStyle> display;
        public StyleEnum<Position> position;
        public StyleEnum<FlexDirection> flexDirection;
        public StyleEnum<Wrap> flexWrap;
        public StyleEnum<Align> alignItems;
        public StyleEnum<Align> alignSelf;
        public StyleEnum<WhiteSpace> whiteSpace;
        public StyleFloat flexGrow;
        public StyleFloat flexShrink;
        public StyleLength flexBasis;
        public StyleLength width;
        public StyleLength height;
        public StyleLength minWidth;
        public StyleLength minHeight;
        public StyleLength maxWidth;
        public StyleLength maxHeight;
        public StyleLength left;
        public StyleLength right;
        public StyleLength top;
        public StyleLength bottom;
        public StyleLength marginLeft;
        public StyleLength marginRight;
        public StyleLength marginTop;
        public StyleLength marginBottom;
        public StyleLength paddingLeft;
        public StyleLength paddingRight;
        public StyleLength paddingTop;
        public StyleLength paddingBottom;
    }

    public sealed class ResolvedStyle
    {
        public float width;
        public float height;
    }

    public sealed class GeometryChangedEvent : EventBase
    {
        public Rect newRect { get; set; }
        public Rect oldRect { get; set; }
    }

    public class EventBase
    {
        public object target { get; set; }
        public void StopPropagation() { }
        public void PreventDefault() { }
    }

    public delegate void EventCallback<in TEventType>(TEventType evt);

    public class ChangeEvent<T> : EventBase
    {
        public T newValue { get; set; }
        public T previousValue { get; set; }
    }

    public class KeyDownEvent : EventBase
    {
        public KeyCode keyCode { get; set; }
        public bool ctrlKey { get; set; }
        public bool commandKey { get; set; }
        public bool shiftKey { get; set; }
    }

    public class ClickEvent : EventBase
    {
        public int clickCount { get; set; }
        public int button { get; set; }
    }

    public class PointerDownEvent : EventBase
    {
        public int button { get; set; }
        public int pointerId { get; set; }
        public Vector3 position { get; set; }
    }
    public class FocusOutEvent : EventBase { }

    public class PointerMoveEvent : EventBase
    {
        public int button { get; set; }
        public int pointerId { get; set; }
        public Vector3 position { get; set; }
    }
    public class PointerUpEvent : EventBase
    {
        public int button { get; set; }
        public int pointerId { get; set; }
        public Vector3 position { get; set; }
    }

    public class PointerCancelEvent : EventBase
    {
        public int button { get; set; }
        public int pointerId { get; set; }
        public Vector3 position { get; set; }
    }
    public class PointerLeaveEvent : EventBase { }

    public class WheelEvent : EventBase { }

    public interface IVisualElementScheduledItem
    {
        IVisualElementScheduledItem StartingIn(long delayMs);
    }

    public sealed class ScheduledItem : IVisualElementScheduledItem
    {
        public IVisualElementScheduledItem StartingIn(long delayMs) { return this; }
    }

    public sealed class Scheduler
    {
        public IVisualElementScheduledItem Execute(Action action) { return new ScheduledItem(); }
    }

    public class FocusController
    {
        public VisualElement focusedElement { get; set; }
    }

    public class VisualElementPanel
    {
        public VisualElement visualTree { get; set; }
    }

    public class VisualElement
    {
        public string name { get; set; }
        public bool focusable { get; set; }
        public int tabIndex { get; set; }
        public string tooltip { get; set; }
        public object userData { get; set; }
        public VisualElement parent { get; private set; }
        public bool enabledSelf { get { return true; } }
        public int childCount { get { return _children.Count; } }
        public VisualElement this[int index] { get { return _children[index]; } }
        public InlineStyle style { get; } = new InlineStyle();
        public ResolvedStyle resolvedStyle { get; } = new ResolvedStyle();
        public VisualElementPanel panel { get; set; }
        public PickingMode pickingMode { get; set; }
        public UnityEngine.Rect worldBound { get; set; }
        public FocusController focusController { get; } = new FocusController();
        public void SendEvent(EventBase evt) { }
        public Scheduler schedule { get; } = new Scheduler();
        private readonly List<VisualElement> _children = new List<VisualElement>();

        public T Q<T>(string name = null, string className = null) where T : VisualElement { return null; }
        public VisualElement Q(string name = null, string className = null) { return null; }
        public void Add(VisualElement child) { _children.Add(child); child.parent = this; }
        public void Insert(int index, VisualElement child) { _children.Add(child); child.parent = this; }
        public bool Remove(VisualElement child) { return _children.Remove(child); }
        public int IndexOf(VisualElement child) { return _children.IndexOf(child); }
        public void Clear() { _children.Clear(); }
        public void RemoveFromHierarchy() { parent = null; }
        public void BringToFront() { }
        public void AddToClassList(string className) { }
        public bool ClassListContains(string className) { return false; }
        public IEnumerable<VisualElement> Children() { return _children; }
        public void RemoveFromClassList(string className) { }
        public void EnableInClassList(string className, bool enable) { }
        public void Focus() { }
        public void Blur() { }
        public void SetEnabled(bool value) { }
        public void CapturePointer(int pointerId) { }
        public void ReleasePointer(int pointerId) { }
        public bool HasPointerCapture(int pointerId) { return false; }
        public void RegisterCallback<T>(EventCallback<T> callback, TrickleDown useTrickleDown = TrickleDown.NoTrickleDown) { }
        public void UnregisterCallback<T>(EventCallback<T> callback, TrickleDown useTrickleDown = TrickleDown.NoTrickleDown) { }
    }

    public class TextElement : VisualElement
    {
        public string text { get; set; }
    }

    public class Label : TextElement
    {
        public Label() { }
        public Label(string text) { this.text = text; }
    }

    public class Button : TextElement
    {
        public event Action clicked;
        public Button() { }
        public Button(Action clickEvent) { clicked += clickEvent; }
    }

    public class Image : VisualElement
    {
        public Texture2D image { get; set; }
        public ScaleMode scaleMode { get; set; }
    }

    public class TextField : VisualElement
    {
        public string value { get; set; } = string.Empty;
        public string placeholderText { get; set; } = string.Empty;
        public TextEdition textEdition { get; } = new TextEdition();
        public void SetValueWithoutNotify(string newValue) { value = newValue; }
        public void RegisterValueChangedCallback(EventCallback<ChangeEvent<string>> callback) { }
        public void SelectAll() { }
    }
    public class TextEdition { public string placeholder { get; set; } = string.Empty; }

    public class ScrollView : VisualElement
    {
        public ScrollView() { }
        public ScrollView(ScrollViewMode mode) { }
        public Vector2 scrollOffset { get; set; }
        public ScrollerVisibility horizontalScrollerVisibility { get; set; }
        public ScrollerVisibility verticalScrollerVisibility { get; set; }
        public Scroller verticalScroller { get; } = new Scroller();
    }

    public class Scroller : VisualElement { }

    public class Foldout : TextElement
    {
        public bool value { get; set; }
    }

    public class VisualTreeAsset : ScriptableObject
    {
        public void CloneTree(VisualElement target) { }
    }
}
