using UnityEditor;
using UnityEngine;

namespace LazyCoder.Core.Editor
{
    [CustomPropertyDrawer(typeof(MinMaxSliderAttribute))]
    public class MinMaxSliderDrawer : PropertyDrawer
    {
        private const float FieldWidth = 48f;
        private const float Gap = 4f;

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            var range = (MinMaxSliderAttribute)attribute;
            bool isInt = property.propertyType == SerializedPropertyType.Vector2Int;

            if (!isInt && property.propertyType != SerializedPropertyType.Vector2)
            {
                EditorGUI.LabelField(position, label.text, "[MinMaxSlider] needs a Vector2 or Vector2Int");
                return;
            }

            EditorGUI.BeginProperty(position, label, property);

            Rect rect = EditorGUI.PrefixLabel(position, GUIUtility.GetControlID(FocusType.Passive), label);
            int indent = EditorGUI.indentLevel;
            EditorGUI.indentLevel = 0;

            var minRect = new Rect(rect.x, rect.y, FieldWidth, rect.height);
            var maxRect = new Rect(rect.xMax - FieldWidth, rect.y, FieldWidth, rect.height);
            var sliderRect = new Rect(minRect.xMax + Gap, rect.y, rect.width - 2f * (FieldWidth + Gap), rect.height);

            Vector2 value = isInt ? property.vector2IntValue : property.vector2Value;
            float min = value.x;
            float max = value.y;

            EditorGUI.BeginChangeCheck();

            min = EditorGUI.FloatField(minRect, min);

            if (sliderRect.width > 0f)
                EditorGUI.MinMaxSlider(sliderRect, ref min, ref max, range.Min, range.Max);

            max = EditorGUI.FloatField(maxRect, max);

            if (EditorGUI.EndChangeCheck())
            {
                min = Mathf.Clamp(min, range.Min, range.Max);
                max = Mathf.Clamp(max, min, range.Max);

                if (isInt)
                    property.vector2IntValue = new Vector2Int(Mathf.RoundToInt(min), Mathf.RoundToInt(max));
                else
                    property.vector2Value = new Vector2(min, max);
            }

            EditorGUI.indentLevel = indent;
            EditorGUI.EndProperty();
        }
    }
}
