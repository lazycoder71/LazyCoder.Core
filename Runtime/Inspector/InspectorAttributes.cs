using System;

// Names and signatures mirror Alchemy's so call sites migrate by swapping `using Alchemy.Inspector;` for this namespace.
// None of these derive from PropertyAttribute on purpose: Unity gives a field only one PropertyDrawer, so
// [Required, AssetsOnly, ReadOnly] could never stack. They are read by InspectorEditor (LazyCoder.Core.Editor) instead,
// which still hands leaf fields to PropertyField, so Unity's own [Range] / [Min] / [Tooltip] / [MinMaxSlider] keep working.
namespace LazyCoder.Inspector
{
    /// <summary>Bold heading with a separator line above the member.</summary>
    [AttributeUsage(AttributeTargets.Field | AttributeTargets.Property | AttributeTargets.Method)]
    public sealed class TitleAttribute : Attribute
    {
        public readonly string Title;
        public readonly string Subtitle;

        public TitleAttribute(string title, string subtitle = null)
        {
            Title = title;
            Subtitle = subtitle;
        }
    }

    /// <summary>Draws the method as a button. Parameters get their default values.</summary>
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class ButtonAttribute : Attribute
    {
    }

    /// <summary>Shown but not editable.</summary>
    [AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
    public sealed class ReadOnlyAttribute : Attribute
    {
    }

    /// <summary>Error box while the reference (or string) is empty.</summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class RequiredAttribute : Attribute
    {
        public readonly string Message;

        public RequiredAttribute(string message = null)
        {
            Message = message;
        }
    }

    /// <summary>The object picker refuses scene objects.</summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class AssetsOnlyAttribute : Attribute
    {
    }

    /// <summary>Visible only while the named bool field, property or parameterless method is true.</summary>
    [AttributeUsage(AttributeTargets.Field | AttributeTargets.Property | AttributeTargets.Method)]
    public sealed class ShowIfAttribute : Attribute
    {
        public readonly string Condition;

        public ShowIfAttribute(string condition)
        {
            Condition = condition;
        }
    }

    /// <summary>Hidden while the named bool field, property or parameterless method is true.</summary>
    [AttributeUsage(AttributeTargets.Field | AttributeTargets.Property | AttributeTargets.Method)]
    public sealed class HideIfAttribute : Attribute
    {
        public readonly string Condition;

        public HideIfAttribute(string condition)
        {
            Condition = condition;
        }
    }

    [AttributeUsage(AttributeTargets.Field | AttributeTargets.Property | AttributeTargets.Method)]
    public sealed class LabelTextAttribute : Attribute
    {
        public readonly string Text;

        public LabelTextAttribute(string text)
        {
            Text = text;
        }
    }

    [AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
    public sealed class LabelWidthAttribute : Attribute
    {
        public readonly float Width;

        public LabelWidthAttribute(float width)
        {
            Width = width;
        }
    }

    /// <summary>Calls the named method (no parameter, or one taking the new value) after the field changes in the inspector.</summary>
    [AttributeUsage(AttributeTargets.Field, AllowMultiple = true)]
    public sealed class OnValueChangedAttribute : Attribute
    {
        public readonly string MethodName;

        public OnValueChangedAttribute(string methodName)
        {
            MethodName = methodName;
        }
    }

    /// <summary>
    /// Error box while the named condition is false: a method taking the field value or nothing and returning bool,
    /// or a bool field / property.
    /// </summary>
    [AttributeUsage(AttributeTargets.Field, AllowMultiple = true)]
    public sealed class ValidateInputAttribute : Attribute
    {
        public readonly string Condition;
        public readonly string Message;

        public ValidateInputAttribute(string condition, string message = null)
        {
            Condition = condition;
            Message = message;
        }
    }

    /// <summary>
    /// Thumbnail of the referenced asset next to the field. With <see cref="HideField"/> the thumbnail replaces
    /// the field: click it to open the object picker, drop an asset on it, right-click to ping or clear.
    /// </summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class PreviewAttribute : Attribute
    {
        public readonly float Size;

        /// <summary>Draws only the thumbnail, which picks the object itself, instead of the object field beside it.</summary>
        public bool HideField { get; set; }

        public PreviewAttribute(float size = 40f)
        {
            Size = size;
        }
    }

    /// <summary>Embeds the referenced object's inspector under the field.</summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class InlineEditorAttribute : Attribute
    {
    }

    /// <summary>
    /// Draws a serializable class/struct's members in place, without its foldout or label: for a field that is alone in
    /// its tab or box, where the foldout would only repeat the group's name.
    /// </summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class InlinePropertyAttribute : Attribute
    {
    }

    /// <summary>
    /// On an array/List of a serializable class/struct: each element's header shows its index and the value of the
    /// element's serialized field <see cref="Member"/> (enum, string, number, bool or object name) instead of
    /// "Element N", plus a chip of the Color field <see cref="ColorMember"/> when given. Both follow edits live.
    /// </summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class ListElementLabelAttribute : Attribute
    {
        public readonly string Member;
        public string ColorMember { get; set; }

        public ListElementLabelAttribute(string member)
        {
            Member = member;
        }
    }

    /// <summary>Shows a non-serialized field or a property; editable when it has a setter and no [ReadOnly].</summary>
    [AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
    public sealed class ShowInInspectorAttribute : Attribute
    {
    }
}
