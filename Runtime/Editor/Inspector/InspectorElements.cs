using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;
using SearchService = UnityEditor.Search.SearchService;

namespace LazyCoder.Inspector.Editor
{
    internal static class InspectorElements
    {
        private const string LabelClass = "unity-base-field__label";
        private const string AlignedClass = "unity-base-field__aligned";

        private static Color LineColor => new(0.5f, 0.5f, 0.5f, 0.45f);
        public static Color AccentColor => new(0.23f, 0.5f, 0.9f);
        public static Color BorderColor => EditorGUIUtility.isProSkin ? new Color(0f, 0f, 0f, 0.4f) : new Color(0f, 0f, 0f, 0.22f);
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
            bool allowSceneObjects = !member.Has<AssetsOnlyAttribute>();
            PreviewAttribute preview = member.Get<PreviewAttribute>();

            VisualElement root;

            if (preview != null && preview.HideField)
            {
                root = new PreviewPickerField(label, property, type, allowSceneObjects, preview.Size);
            }
            else
            {
                var field = new ObjectField(label) { objectType = type, allowSceneObjects = allowSceneObjects };
                field.AddToClassList(BaseField<Object>.alignedFieldUssClassName);
                field.BindProperty(property);

                root = preview != null ? WithPreview(field, property, preview.Size) : field;
            }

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

            void Refresh() => ShowThumbnail(image, property.objectReferenceValue);

            Refresh();
            row.TrackPropertyValue(property, _ => Refresh());
            return row;
        }

        /// <summary>Shows <paramref name="target"/> in <paramref name="image"/>, sprites and textures as they are, anything else by its asset preview.</summary>
        private static void ShowThumbnail(Image image, Object target)
        {
            image.userData = target;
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
                image.schedule.Execute(() =>
                {
                    // Skip if the field moved on to another object meanwhile.
                    if (image.userData == (object)target)
                        ShowThumbnail(image, target);
                }).StartingIn(150);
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

        /// <summary>
        /// [Preview(HideField = true)]: the thumbnail is the whole input, built from UI Toolkit only. A click opens the picker
        /// of a hidden ObjectField bound to the property, through its internal ShowObjectSelector (what its own ⊙ button
        /// calls), so it is the very picker an object field opens, filtered by type, writing through the binding with undo.
        /// Public APIs either answer through IMGUI commands (EditorGUIUtility.ShowObjectPicker) or open the Search
        /// window unfiltered (SearchService.ShowObjectPicker), which stays only as the fallback for a Unity without the method.
        /// </summary>
        private sealed class PreviewPickerField : BaseField<Object>
        {
            private static Color Background => EditorGUIUtility.isProSkin ? new Color(0.16f, 0.16f, 0.16f) : new Color(0.93f, 0.93f, 0.93f);
            private static Color Border => EditorGUIUtility.isProSkin ? new Color(0.1f, 0.1f, 0.1f) : new Color(0.6f, 0.6f, 0.6f);
            private static Color BorderHover => EditorGUIUtility.isProSkin ? new Color(0.4f, 0.4f, 0.4f) : new Color(0.4f, 0.4f, 0.4f);
            private static Color BorderDrop => new(0.23f, 0.5f, 0.9f);

            private static readonly MethodInfo ShowObjectSelector =
                typeof(ObjectField).GetMethod("ShowObjectSelector", BindingFlags.Instance | BindingFlags.NonPublic, null, Type.EmptyTypes, null);

            private readonly VisualElement _box;
            private readonly ObjectField _picker;
            private readonly Image _image;
            private readonly Label _empty;
            private readonly SerializedProperty _property;
            private readonly Type _type;
            private readonly bool _allowSceneObjects;
            private bool _hover;
            private bool _dropping;

            public PreviewPickerField(string label, SerializedProperty property, Type type, bool allowSceneObjects, float size)
                : this(label, new VisualElement(), property, type, allowSceneObjects, size) { }

            private PreviewPickerField(string label, VisualElement box, SerializedProperty property, Type type, bool allowSceneObjects, float size)
                : base(label, box)
            {
                _box = box;
                _property = property;
                _type = type;
                _allowSceneObjects = allowSceneObjects;

                AddToClassList(alignedFieldUssClassName);

                IStyle s = box.style;
                // The input USS sets a flex-basis, which beats width along the row: pin all three or the box collapses.
                s.width = s.height = size;
                s.flexBasis = s.minWidth = size;
                s.flexGrow = s.flexShrink = 0;
                s.backgroundColor = Background;
                s.borderTopWidth = s.borderBottomWidth = s.borderLeftWidth = s.borderRightWidth = 1;
                s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = 3;
                s.paddingTop = s.paddingBottom = s.paddingLeft = s.paddingRight = 3;

                _image = new Image { scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore, style = { flexGrow = 1 } };
                _empty = new Label
                {
                    pickingMode = PickingMode.Ignore,
                    style =
                    {
                        position = Position.Absolute, left = 0, right = 0, top = 0, bottom = 0,
                        unityTextAlign = TextAnchor.MiddleCenter, whiteSpace = WhiteSpace.Normal,
                        fontSize = 10, opacity = 0.6f,
                    },
                };
                box.Add(_image);
                box.Add(_empty);

                // Never shown, only bound: hidden elements still bind once attached to the panel.
                _picker = new ObjectField { objectType = type, allowSceneObjects = allowSceneObjects, style = { display = DisplayStyle.None } };
                _picker.BindProperty(property);
                hierarchy.Add(_picker);

                box.RegisterCallback<PointerEnterEvent>(_ => SetHover(true));
                box.RegisterCallback<PointerLeaveEvent>(_ => SetHover(false));
                box.RegisterCallback<PointerDownEvent>(OnPointerDown);
                box.RegisterCallback<DragUpdatedEvent>(OnDragUpdated);
                box.RegisterCallback<DragPerformEvent>(OnDragPerform);
                box.RegisterCallback<DragLeaveEvent>(_ => SetDropping(false));
                box.RegisterCallback<DragExitedEvent>(_ => SetDropping(false));
                box.AddManipulator(new ContextualMenuManipulator(BuildContextMenu));

                this.TrackPropertyValue(property, _ => Refresh());
                Refresh();
            }

            private Object Current => _property.hasMultipleDifferentValues ? null : _property.objectReferenceValue;

            private void Refresh()
            {
                bool mixed = _property.hasMultipleDifferentValues;
                Object target = Current;
                string none = $"None\n({ObjectNames.NicifyVariableName(_type.Name)})";

                ShowThumbnail(_image, target);
                _empty.text = mixed ? "\u2014" : none;
                _empty.style.display = target == null ? DisplayStyle.Flex : DisplayStyle.None;
                _box.tooltip = target != null ? target.name : mixed ? "Mixed values" : none.Replace('\n', ' ');
                UpdateBorder();
            }

            private void SetHover(bool hover)
            {
                _hover = hover;
                UpdateBorder();
            }

            private void SetDropping(bool dropping)
            {
                _dropping = dropping;
                UpdateBorder();
            }

            private void UpdateBorder()
            {
                Color color = _dropping ? BorderDrop : _hover && enabledInHierarchy ? BorderHover : Border;
                IStyle s = _box.style;
                s.borderTopColor = s.borderBottomColor = s.borderLeftColor = s.borderRightColor = color;
            }

            private void OnPointerDown(PointerDownEvent evt)
            {
                if (evt.button != 0 || !enabledInHierarchy)
                    return;

                evt.StopPropagation();

                if (ShowObjectSelector != null)
                {
                    ShowObjectSelector.Invoke(_picker, null);
                    return;
                }

                SearchService.ShowObjectPicker((picked, canceled) =>
                {
                    if (!canceled)
                        Assign(picked);
                }, _ => { }, $"t:{_type.Name}", _type.Name, _type);
            }

            private void BuildContextMenu(ContextualMenuPopulateEvent evt)
            {
                Object current = Current;
                bool canEdit = enabledInHierarchy;

                evt.menu.AppendAction("Ping", _ => EditorGUIUtility.PingObject(current),
                                      current != null ? DropdownMenuAction.Status.Normal : DropdownMenuAction.Status.Disabled);
                evt.menu.AppendAction("Clear", _ => Assign(null),
                                      canEdit && (current != null || _property.hasMultipleDifferentValues)
                                          ? DropdownMenuAction.Status.Normal
                                          : DropdownMenuAction.Status.Disabled);
            }

            private void OnDragUpdated(DragUpdatedEvent evt)
            {
                bool accepted = enabledInHierarchy && FindAssignable(DragAndDrop.objectReferences) != null;
                DragAndDrop.visualMode = accepted ? DragAndDropVisualMode.Generic : DragAndDropVisualMode.Rejected;
                SetDropping(accepted);
                evt.StopPropagation();
            }

            private void OnDragPerform(DragPerformEvent evt)
            {
                SetDropping(false);
                Object dropped = enabledInHierarchy ? FindAssignable(DragAndDrop.objectReferences) : null;
                if (dropped == null)
                    return;

                DragAndDrop.AcceptDrag();
                Assign(dropped);
                evt.StopPropagation();
            }

            /// <summary>The first dragged object that fits, looking inside its asset too (a Texture dropped on a Sprite field).</summary>
            private Object FindAssignable(Object[] candidates)
            {
                foreach (Object candidate in candidates)
                {
                    if (candidate == null || (!_allowSceneObjects && !EditorUtility.IsPersistent(candidate)))
                        continue;

                    if (_type.IsInstanceOfType(candidate))
                        return candidate;

                    string path = AssetDatabase.GetAssetPath(candidate);
                    if (string.IsNullOrEmpty(path))
                        continue;

                    Object inner = AssetDatabase.LoadAllAssetsAtPath(path).FirstOrDefault(asset => _type.IsInstanceOfType(asset));
                    if (inner != null)
                        return inner;
                }

                return null;
            }

            private void Assign(Object target)
            {
                if (target != null && (!_type.IsInstanceOfType(target) || (!_allowSceneObjects && !EditorUtility.IsPersistent(target))))
                    return;

                _property.serializedObject.Update();
                _property.objectReferenceValue = target;
                _property.serializedObject.ApplyModifiedProperties();
                Refresh();
            }
        }
    }
}
