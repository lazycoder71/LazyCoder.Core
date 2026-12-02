using System;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace LazyCoder.Inspector.Editor
{
    internal static class InspectorElements
    {
        private const string LabelClass = "unity-base-field__label";
        private const string AlignedClass = "unity-base-field__aligned";

        private static Color LineColor => new(0.5f, 0.5f, 0.5f, 0.45f);
        private static Color BorderColor => EditorGUIUtility.isProSkin ? new Color(0f, 0f, 0f, 0.4f) : new Color(0f, 0f, 0f, 0.22f);
        private static Color BoxColor => EditorGUIUtility.isProSkin ? new Color(1f, 1f, 1f, 0.03f) : new Color(0f, 0f, 0f, 0.03f);

        public static VisualElement Title(TitleAttribute title)
        {
            var root = new VisualElement { style = { marginTop = 8, marginBottom = 3 } };
            root.Add(new Label(title.Title) { style = { unityFontStyleAndWeight = FontStyle.Bold, paddingLeft = 3 } });

            if (!string.IsNullOrEmpty(title.Subtitle))
                root.Add(new Label(title.Subtitle) { style = { fontSize = 10, opacity = 0.7f, paddingLeft = 3 } });

            root.Add(new VisualElement { style = { height = 1, marginTop = 2, backgroundColor = LineColor } });
            return root;
        }

        public static VisualElement Header(HeaderAttribute header) =>
            new Label(header.header) { style = { unityFontStyleAndWeight = FontStyle.Bold, marginTop = 8, paddingLeft = 3 } };

        public static void StyleBox(VisualElement element)
        {
            IStyle s = element.style;
            s.borderTopWidth = s.borderBottomWidth = s.borderLeftWidth = s.borderRightWidth = 1;
            s.borderTopColor = s.borderBottomColor = s.borderLeftColor = s.borderRightColor = BorderColor;
            s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = 3;
            s.paddingTop = s.paddingBottom = 3;
            s.paddingLeft = s.paddingRight = 5;
            s.marginTop = s.marginBottom = 2;
            s.backgroundColor = BoxColor;
        }

        /// <summary>
        /// Fixes the width of the first field label under <paramref name="root"/>; a negative width sizes it to its text.
        /// The field leaves Unity's aligned-label logic, which would otherwise reset the width on every layout.
        /// </summary>
        public static void SetLabelWidth(VisualElement root, float width)
        {
            root.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                var label = root.Q<Label>(className: LabelClass);
                if (label == null)
                    return;

                label.parent.RemoveFromClassList(AlignedClass);

                if (width >= 0f)
                {
                    label.style.width = label.style.minWidth = label.style.maxWidth = width;
                }
                else
                {
                    label.style.width = label.style.minWidth = StyleKeyword.Auto;
                    label.style.paddingRight = 4;
                }
            });
        }

        public static VisualElement MethodButton(InspectorContext context, InspectorMember member, string ownerPath)
        {
            string text = member.Get<LabelTextAttribute>()?.Text ?? ObjectNames.NicifyVariableName(member.Name);

            var button = new Button { text = text, style = { height = 22, marginTop = 1, marginBottom = 1 } };
            button.clicked += () =>
            {
                Undo.RecordObjects(context.Targets, text);

                object[] args = InspectorReflection.GetDefaultArguments(member.Method);
                if (member.IsStatic)
                {
                    InspectorReflection.Invoke(member.Method, null, args);
                }
                else
                {
                    foreach (object owner in context.GetOwners(ownerPath))
                        if (owner != null)
                            InspectorReflection.Invoke(member.Method, owner, args);
                }

                context.MarkDirty();
                context.SerializedObject.Update();
            };

            return button;
        }

        /// <summary>Object reference drawn by hand, for [AssetsOnly], [Preview] and [InlineEditor].</summary>
        public static VisualElement ObjectReferenceField(InspectorContext context, SerializedProperty property, string label, InspectorMember member)
        {
            Type type = typeof(Object).IsAssignableFrom(member.ValueType) ? member.ValueType : typeof(Object);

            var field = new ObjectField(label) { objectType = type, allowSceneObjects = !member.Has<AssetsOnlyAttribute>() };
            field.AddToClassList(BaseField<Object>.alignedFieldUssClassName);
            field.BindProperty(property);

            VisualElement root = field;

            PreviewAttribute preview = member.Get<PreviewAttribute>();
            if (preview != null)
                root = WithPreview(field, property, preview.Size);

            if (member.Has<InlineEditorAttribute>())
                root = WithInlineEditor(context, root, property);

            return root;
        }

        #region Functions -> Private

        private static VisualElement WithPreview(VisualElement field, SerializedProperty property, float size)
        {
            var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            field.style.flexGrow = 1;
            field.style.flexShrink = 1;
            field.style.minWidth = 0;

            var image = new Image
            {
                scaleMode = ScaleMode.ScaleToFit,
                style = { width = size, height = size, flexShrink = 0, marginLeft = 4 },
            };

            row.Add(field);
            row.Add(image);

            void Refresh()
            {
                Object target = property.objectReferenceValue;
                image.sprite = null;
                image.image = null;

                switch (target)
                {
                    case null:
                        return;
                    case Sprite sprite:
                        image.sprite = sprite;
                        return;
                    case Texture texture:
                        image.image = texture;
                        return;
                }

                // Asset previews render asynchronously: show the icon meanwhile and poll until the real one exists.
                Texture2D thumbnail = AssetPreview.GetAssetPreview(target);
                image.image = thumbnail != null ? thumbnail : AssetPreview.GetMiniThumbnail(target);
                if (thumbnail == null && AssetPreview.IsLoadingAssetPreviews())
                    image.schedule.Execute(Refresh).StartingIn(150);
            }

            Refresh();
            row.TrackPropertyValue(property, _ => Refresh());
            return row;
        }

        private static VisualElement WithInlineEditor(InspectorContext context, VisualElement field, SerializedProperty property)
        {
            var root = new VisualElement();
            var foldout = new Foldout { value = false, style = { marginLeft = 12 } };
            StyleBox(foldout.contentContainer);
            root.Add(field);
            root.Add(foldout);

            void Rebuild()
            {
                foldout.Clear();
                Object target = property.hasMultipleDifferentValues ? null : property.objectReferenceValue;

                // Embedding an object in its own inspector would recurse until the stack overflows.
                bool show = target != null && !context.Targets.Contains(target);
                foldout.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
                if (!show)
                    return;

                foldout.text = target.name;
                foldout.Add(new InspectorElement(target));
            }

            Rebuild();
            root.TrackPropertyValue(property, _ => Rebuild());
            return root;
        }

        #endregion
    }
}
