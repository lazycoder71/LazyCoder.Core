using System;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace LazyCoder.Inspector.Editor
{
    internal sealed class InspectorContext
    {
        public readonly SerializedObject SerializedObject;

        public InspectorContext(SerializedObject serializedObject)
        {
            SerializedObject = serializedObject;
        }

        public Object[] Targets => SerializedObject.targetObjects;

        /// <summary>The live object holding the members at <paramref name="ownerPath"/>, one per inspected target.</summary>
        public object[] GetOwners(string ownerPath) =>
            Targets.Select(t => InspectorReflection.GetValueAtPath(t, ownerPath)).ToArray();

        public object GetFirstOwner(string ownerPath) =>
            InspectorReflection.GetValueAtPath(SerializedObject.targetObject, ownerPath);

        public void MarkDirty()
        {
            foreach (Object target in Targets)
                if (target != null)
                    EditorUtility.SetDirty(target);
        }
    }

    internal static class InspectorBuilder
    {
        private const long ConditionPollMs = 100;
        private const long ValidationPollMs = 500;

        #region Functions -> Public

        public static void BuildRoot(VisualElement root, SerializedObject serializedObject)
        {
            var context = new InspectorContext(serializedObject);

            SerializedProperty script = serializedObject.FindProperty("m_Script");
            if (script != null)
            {
                var scriptField = new PropertyField(script);
                scriptField.BindProperty(script);
                scriptField.SetEnabled(false);
                root.Add(scriptField);
            }

            BuildMembers(root, context, serializedObject.targetObject.GetType(), null);
        }

        /// <summary>
        /// Adds every member of <paramref name="type"/> to <paramref name="parent"/>. <paramref name="ownerProperty"/>
        /// is the serialized object/struct holding them, or null for the inspected target itself.
        /// </summary>
        public static void BuildMembers(VisualElement parent, InspectorContext context, Type type, SerializedProperty ownerProperty)
        {
            string ownerPath = ownerProperty?.propertyPath;
            InspectorMember[] members = InspectorReflection.GetMembers(type);
            var groups = new InspectorGroupTree(parent, type, members);

            foreach (InspectorMember member in members)
            {
                VisualElement field = BuildMember(context, member, ownerProperty, ownerPath);
                if (field == null)
                    continue;

                // The wrapper carries the title too, so ShowIf hides both and a horizontal group lays them out as one.
                var wrapper = new VisualElement();
                TitleAttribute title = member.Get<TitleAttribute>();
                if (title != null)
                    wrapper.Add(InspectorElements.Title(title));
                wrapper.Add(field);

                ApplyVisibility(wrapper, context, member, ownerPath);
                groups.Add(member, wrapper);
            }
        }

        /// <summary>A serializable class/struct expanded by the builder, keeping isExpanded like Unity's own foldouts.</summary>
        public static Foldout NestedFoldout(InspectorContext context, SerializedProperty property, string label, Type type)
        {
            var foldout = new Foldout { text = label, value = property.isExpanded };
            SerializedProperty tracked = property.Copy();

            // ChangeEvent<bool> bubbles up from every Toggle inside the foldout; only its own arrow counts.
            foldout.RegisterValueChangedCallback(e =>
            {
                if (e.target == foldout)
                    tracked.isExpanded = e.newValue;
            });

            BuildMembers(foldout, context, type, property.Copy());
            return foldout;
        }

        #endregion

        #region Functions -> Private

        private static VisualElement BuildMember(InspectorContext context, InspectorMember member, SerializedProperty ownerProperty, string ownerPath)
        {
            switch (member.Kind)
            {
                case InspectorMemberKind.Field:
                    SerializedProperty property = ownerProperty == null
                        ? context.SerializedObject.FindProperty(member.Name)
                        : ownerProperty.FindPropertyRelative(member.Name);

                    if (property != null)
                        return BuildProperty(context, property, member, ownerPath);

                    return member.Has<ShowInInspectorAttribute>() ? InspectorValueField.Create(context, member, ownerPath) : null;

                case InspectorMemberKind.Property:
                    return InspectorValueField.Create(context, member, ownerPath);

                case InspectorMemberKind.Method:
                    return InspectorElements.MethodButton(context, member, ownerPath);

                default:
                    return null;
            }
        }

        private static VisualElement BuildProperty(InspectorContext context, SerializedProperty property, InspectorMember member, string ownerPath)
        {
            string label = member.Get<LabelTextAttribute>()?.Text ?? property.displayName;
            bool isCollection = property.isArray && property.propertyType != SerializedPropertyType.String;

            VisualElement field;
            bool drawnByHand = true;

            if (property.propertyType == SerializedPropertyType.ManagedReference)
            {
                field = new InspectorManagedReferenceElement(context, property, label, member.ValueType);
            }
            else if (isCollection && InspectorReflection.NeedsCustomList(member))
            {
                field = new InspectorListElement(context, property, label,
                                                 InspectorReflection.GetElementType(member.ValueType), member.IsSerializeReference,
                                                 member.Get<ListElementLabelAttribute>());
            }
            else if (!isCollection && property.propertyType == SerializedPropertyType.Generic && member.Has<InlinePropertyAttribute>() &&
                     InspectorReflection.CanNest(member.ValueType))
            {
                // Leaves still go through PropertyField, so the nested type's own [Header] / [Range] / [Tooltip] keep working.
                field = new VisualElement();
                BuildMembers(field, context, member.ValueType, property.Copy());
            }
            else if (!isCollection && property.propertyType == SerializedPropertyType.Generic && InspectorReflection.NeedsNestedBuild(member))
            {
                field = NestedFoldout(context, property, label, member.ValueType);
            }
            else if (property.propertyType == SerializedPropertyType.ObjectReference &&
                     (member.Has<AssetsOnlyAttribute>() || member.Has<PreviewAttribute>() || member.Has<InlineEditorAttribute>()))
            {
                field = InspectorElements.ObjectReferenceField(context, property, label, member);
            }
            else
            {
                var propertyField = new PropertyField(property, label);
                propertyField.BindProperty(property);
                field = propertyField;
                drawnByHand = false;
            }

            var container = new VisualElement();

            // PropertyField draws Unity's decorators and tooltip itself; hand-built fields have to.
            if (drawnByHand)
            {
                foreach (SpaceAttribute space in member.GetAll<SpaceAttribute>())
                    container.Add(new VisualElement { style = { height = space.height } });

                HeaderAttribute header = member.Get<HeaderAttribute>();
                if (header != null)
                    container.Add(InspectorElements.Header(header));

                field.tooltip = member.Get<TooltipAttribute>()?.tooltip;
            }

            container.Add(field);

            if (member.Has<ReadOnlyAttribute>())
                field.SetEnabled(false);

            LabelWidthAttribute labelWidth = member.Get<LabelWidthAttribute>();
            if (labelWidth != null)
                InspectorElements.SetLabelWidth(field, labelWidth.Width);

            RequiredAttribute required = member.Get<RequiredAttribute>();
            if (required != null)
                AddRequired(container, property, label, required);

            foreach (ValidateInputAttribute validate in member.GetAll<ValidateInputAttribute>())
                AddValidation(container, context, member, ownerPath, validate);

            foreach (OnValueChangedAttribute onChanged in member.GetAll<OnValueChangedAttribute>())
                AddValueChanged(container, context, property, member, ownerPath, onChanged);

            return container;
        }

        private static void ApplyVisibility(VisualElement wrapper, InspectorContext context, InspectorMember member, string ownerPath)
        {
            ShowIfAttribute showIf = member.Get<ShowIfAttribute>();
            HideIfAttribute hideIf = member.Get<HideIfAttribute>();
            if (showIf == null && hideIf == null)
                return;

            void Refresh()
            {
                object owner = context.GetFirstOwner(ownerPath);
                bool visible = true;

                if (showIf != null)
                    visible &= InspectorReflection.EvaluateCondition(owner, showIf.Condition, null, true);
                if (hideIf != null)
                    visible &= !InspectorReflection.EvaluateCondition(owner, hideIf.Condition, null, false);

                wrapper.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            }

            Refresh();

            // Serialized changes refresh at once; the poll covers conditions on runtime state (Play mode, statics).
            wrapper.TrackSerializedObjectValue(context.SerializedObject, _ => Refresh());
            wrapper.schedule.Execute(Refresh).Every(ConditionPollMs);
        }

        private static void AddRequired(VisualElement container, SerializedProperty property, string label, RequiredAttribute required)
        {
            var box = new HelpBox(required.Message ?? $"{label} is required.", HelpBoxMessageType.Error);
            container.Add(box);

            void Refresh(SerializedProperty p) => box.style.display = IsMissing(p) ? DisplayStyle.Flex : DisplayStyle.None;

            Refresh(property);
            container.TrackPropertyValue(property, Refresh);
        }

        private static bool IsMissing(SerializedProperty property)
        {
            if (property.hasMultipleDifferentValues)
                return false;

            return property.propertyType switch
            {
                SerializedPropertyType.ObjectReference => property.objectReferenceValue == null,
                SerializedPropertyType.ExposedReference => property.exposedReferenceValue == null,
                SerializedPropertyType.ManagedReference => property.managedReferenceValue == null,
                SerializedPropertyType.String => string.IsNullOrEmpty(property.stringValue),
                _ => false,
            };
        }

        private static void AddValidation(VisualElement container, InspectorContext context, InspectorMember member, string ownerPath,
                                          ValidateInputAttribute validate)
        {
            var box = new HelpBox(validate.Message ?? $"{ObjectNames.NicifyVariableName(member.Name)} is invalid.", HelpBoxMessageType.Error);
            container.Add(box);

            void Refresh()
            {
                bool valid = true;
                foreach (object owner in context.GetOwners(ownerPath))
                {
                    if (owner == null)
                        continue;

                    object value = member.GetValue(owner);
                    valid &= InspectorReflection.EvaluateCondition(owner, validate.Condition, value, true);
                }

                box.style.display = valid ? DisplayStyle.None : DisplayStyle.Flex;
            }

            Refresh();
            container.TrackSerializedObjectValue(context.SerializedObject, _ => Refresh());
            container.schedule.Execute(Refresh).Every(ValidationPollMs);
        }

        private static void AddValueChanged(VisualElement container, InspectorContext context, SerializedProperty property,
                                            InspectorMember member, string ownerPath, OnValueChangedAttribute onChanged)
        {
            // The binding has already written the new value into the live object when this fires.
            container.TrackPropertyValue(property, _ =>
            {
                foreach (object owner in context.GetOwners(ownerPath))
                    if (owner != null)
                        InspectorReflection.InvokeCallback(owner, onChanged.MethodName, member.GetValue(owner));

                context.MarkDirty();
                context.SerializedObject.Update();
            });
        }

        #endregion
    }
}
