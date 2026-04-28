using UnityEditor;
using UnityEngine;

namespace GameFramework
{
[CustomPropertyDrawer(typeof(Stat))]
public class StatPropertyDrawer : PropertyDrawer
{
	private const float kFieldWidth = 70f;
	private const float kSpacing = 4f;

	public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
	{
		EditorGUI.BeginProperty(position, label, property);

		SerializedProperty valueProperty = property.FindPropertyRelative("_value");
		if (valueProperty == null)
		{
			EditorGUI.LabelField(position, label.text, "Stat field not found");
			EditorGUI.EndProperty();
			return;
		}

		long rawValue = valueProperty.longValue;
		double displayValue = (double)rawValue / Stat.kScale;
		Rect contentRect = EditorGUI.PrefixLabel(position, GUIUtility.GetControlID(FocusType.Passive), label);

		StatRangeAttribute statRangeAttribute = fieldInfo.GetCustomAttributes(typeof(StatRangeAttribute), false).Length > 0
			? (StatRangeAttribute)fieldInfo.GetCustomAttributes(typeof(StatRangeAttribute), false)[0]
			: null;

		EditorGUI.BeginChangeCheck();
		double newValue;
		if (statRangeAttribute != null)
		{
			Rect sliderRect = new Rect(contentRect.x, contentRect.y, Mathf.Max(0f, contentRect.width - kFieldWidth - kSpacing), contentRect.height);
			Rect fieldRect = new Rect(sliderRect.xMax + kSpacing, contentRect.y, kFieldWidth, contentRect.height);

			float sliderValue = Mathf.Clamp((float)displayValue, statRangeAttribute._min, statRangeAttribute._max);
			sliderValue = GUI.HorizontalSlider(sliderRect, sliderValue, statRangeAttribute._min, statRangeAttribute._max);
			newValue = EditorGUI.DoubleField(fieldRect, sliderValue);
			newValue = Mathf.Clamp((float)newValue, statRangeAttribute._min, statRangeAttribute._max);
		}
		else
		{
			newValue = EditorGUI.DoubleField(contentRect, displayValue);
		}

		if (EditorGUI.EndChangeCheck())
		{
			long newRawValue = (long)System.Math.Round(newValue * Stat.kScale, System.MidpointRounding.AwayFromZero);
			valueProperty.longValue = newRawValue;
		}

		EditorGUI.EndProperty();
	}

	public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
	{
		return EditorGUIUtility.singleLineHeight;
	}
}
}