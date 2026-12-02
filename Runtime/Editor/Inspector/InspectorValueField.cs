using System;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace LazyCoder.Inspector.Editor
{
    /// <summary>
    /// [ShowInInspector] members are not serialized, so nothing notifies on change: the field polls its getter,
    /// and skips that while focused so typing is not overwritten.
    /// </summary>
    internal static class InspectorValueField
    {
        private const long PollMs = 200;

        public static VisualElement Create(InspectorContext context, InspectorMember member, string ownerPath)
        {
            string label = member.Get<LabelTextAttribute>()?.Text ?? ObjectNames.NicifyVariableName(member.Name);
            Type type = member.ValueType;

            object Get()
            {
                object owner = member.IsStatic ? null : context.GetFirstOwner(ownerPath);
                if (owner == null && !member.IsStatic)
                    return null;

                try
                {
                    return member.GetValue(owner);
                }
                catch
                {
                    // Getters often assume Play mode (singletons, runtime state); show the default instead of spamming.
                    return null;
                }
            }

            Action<object> set = null;
            if (member.CanWrite && !member.Has<ReadOnlyAttribute>())
            {
                set = value =>
                {
                    Undo.RecordObjects(context.Targets, label);

                    if (member.IsStatic)
                        TrySet(member, null, value);
                    else
                        foreach (object owner in context.GetOwners(ownerPath))
                            if (owner != null)
                                TrySet(member, owner, value);

                    context.MarkDirty();
                    context.SerializedObject.Update();
                };
            }

            VisualElement field = Build(label, type, Get, set);
            field.tooltip = member.Get<TooltipAttribute>()?.tooltip;
            return field;
        }

        #region Functions -> Private

        private static VisualElement Build(string label, Type type, Func<object> get, Action<object> set)
        {
            if (type == typeof(int)) return Bind(new IntegerField(label), get, set);
            if (type == typeof(long)) return Bind(new LongField(label), get, set);
            if (type == typeof(float)) return Bind(new FloatField(label), get, set);
            if (type == typeof(double)) return Bind(new DoubleField(label), get, set);
            if (type == typeof(bool)) return Bind(new Toggle(label), get, set);
            if (type == typeof(string)) return Bind(new TextField(label), get, set);
            if (type == typeof(Vector2)) return Bind(new Vector2Field(label), get, set);
            if (type == typeof(Vector3)) return Bind(new Vector3Field(label), get, set);
            if (type == typeof(Vector4)) return Bind(new Vector4Field(label), get, set);
            if (type == typeof(Vector2Int)) return Bind(new Vector2IntField(label), get, set);
            if (type == typeof(Vector3Int)) return Bind(new Vector3IntField(label), get, set);
            if (type == typeof(Color)) return Bind(new ColorField(label), get, set);
            if (type == typeof(Rect)) return Bind(new RectField(label), get, set);
            if (type == typeof(Bounds)) return Bind(new BoundsField(label), get, set);

            if (type.IsEnum)
            {
                var initial = (Enum)Enum.ToObject(type, 0);
                BaseField<Enum> enumField = type.IsDefined(typeof(FlagsAttribute), false)
                    ? new EnumFlagsField(label, initial)
                    : new EnumField(label, initial);
                return Bind(enumField, get, set, initial);
            }

            if (typeof(Object).IsAssignableFrom(type))
                return Bind(new ObjectField(label) { objectType = type, allowSceneObjects = true }, get, set);

            // No editor for arbitrary types: show what ToString says, read-only.
            return Bind(new TextField(label), () => get()?.ToString() ?? "null", null);
        }

        private static BaseField<T> Bind<T>(BaseField<T> field, Func<object> get, Action<object> set, T fallback = default)
        {
            field.AddToClassList(BaseField<T>.alignedFieldUssClassName);

            void Pull()
            {
                if (IsFocused(field))
                    return;

                field.SetValueWithoutNotify(get() is T value ? value : fallback);
            }

            Pull();
            field.schedule.Execute(Pull).Every(PollMs);

            if (set == null)
                field.SetEnabled(false);
            else
                field.RegisterValueChangedCallback(e => set(e.newValue));

            return field;
        }

        private static bool IsFocused(VisualElement field) =>
            field.panel?.focusController?.focusedElement is VisualElement focused &&
            (focused == field || field.Contains(focused));

        private static void TrySet(InspectorMember member, object owner, object value)
        {
            try
            {
                member.SetValue(owner, value);
            }
            catch (Exception e)
            {
                Debug.LogException(e.InnerException ?? e);
            }
        }

        #endregion
    }
}
