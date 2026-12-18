using UnityEditor;
using UnityEngine;

namespace Yedan.EagleTexturePicker
{
    [CustomPropertyDrawer(typeof(EagleTextureAttribute))]
    internal sealed class EagleTextureAttributeDrawer : PropertyDrawer
    {
        private const float ButtonWidth = 58f;
        private const float Gap = 3f;

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            if (property.propertyType != SerializedPropertyType.ObjectReference ||
                (fieldInfo != null && !typeof(Texture).IsAssignableFrom(fieldInfo.FieldType)))
            {
                EditorGUI.PropertyField(position, property, label, true);
                return;
            }

            EditorGUI.BeginProperty(position, label, property);

            Rect fieldArea = new Rect(
                position.x,
                position.y,
                Mathf.Max(20f, position.width - ButtonWidth - Gap),
                position.height);
            Rect fieldRect = EditorGUI.PrefixLabel(fieldArea, label);

            System.Type objectType = typeof(Texture2D);
            if (fieldInfo != null && typeof(Texture).IsAssignableFrom(fieldInfo.FieldType))
                objectType = fieldInfo.FieldType;

            EditorGUI.BeginChangeCheck();
            UnityEngine.Object assigned = EditorGUI.ObjectField(
                fieldRect,
                GUIContent.none,
                property.objectReferenceValue,
                objectType,
                false);
            if (EditorGUI.EndChangeCheck())
                property.objectReferenceValue = assigned;

            Rect buttonRect = new Rect(position.xMax - ButtonWidth, position.y, ButtonWidth, position.height);
            if (GUI.Button(buttonRect, "EAGLE", EditorStyles.miniButton))
                EagleTexturePickerWindow.OpenForProperty(property);

            EditorGUI.EndProperty();
        }
    }
}
