using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace LazyCoder.Inspector.Editor
{
    /// <summary>
    /// Array/List whose elements need the builder ([SerializeReference] or classes using these attributes).
    /// The ListView is not bound: a bound one would draw each element with a plain PropertyField. It lists indices
    /// instead and applies add/remove/reorder to the SerializedProperty itself.
    /// </summary>
    internal sealed class InspectorListElement : VisualElement
    {
        private readonly InspectorContext _context;
        private readonly SerializedProperty _array;
        private readonly Type _elementType;
        private readonly bool _isManagedReference;
        private readonly bool _buildElements;
        private readonly ListElementLabelAttribute _elementLabel;
        private readonly ListView _list;
        private readonly List<int> _indices = new();

        public InspectorListElement(InspectorContext context, SerializedProperty array, string label, Type elementType, bool isManagedReference,
                                    ListElementLabelAttribute elementLabel = null)
        {
            _context = context;
            _array = array.Copy();
            _elementType = elementType;
            _isManagedReference = isManagedReference;
            _elementLabel = elementLabel;
            _buildElements = InspectorReflection.CanNest(elementType) && InspectorReflection.NeedsBuilder(elementType);

            _list = new ListView
            {
                itemsSource = _indices,
                makeItem = () => new VisualElement(),
                bindItem = BindItem,
                reorderable = true,
                reorderMode = ListViewReorderMode.Animated,
                showAddRemoveFooter = true,
                showFoldoutHeader = true,
                showBorder = true,
                showAlternatingRowBackgrounds = AlternatingRowBackground.ContentOnly,
                showBoundCollectionSize = false,
                headerTitle = label,
                selectionType = SelectionType.Single,
                virtualizationMethod = CollectionVirtualizationMethod.DynamicHeight,
            };

            _list.itemIndexChanged += List_ItemIndexChanged;
            _list.overridingAddButtonBehavior = (_, button) => AddElement(button);
            _list.onRemove = _ => RemoveElement();
            Add(_list);

            var header = _list.Q<Foldout>();
            if (header != null)
            {
                header.value = _array.isExpanded;
                header.RegisterValueChangedCallback(e =>
                {
                    if (e.target == header)
                        _array.isExpanded = e.newValue;
                });
            }

            Refresh();

            // Size changes made elsewhere (undo, another inspector, code) re-list the elements.
            this.TrackPropertyValue(_array.FindPropertyRelative("Array.size"), _ => Refresh());
            RegisterCallback<AttachToPanelEvent>(_ => Undo.undoRedoPerformed += Refresh);
            RegisterCallback<DetachFromPanelEvent>(_ => Undo.undoRedoPerformed -= Refresh);
        }

        #region Functions -> Private

        private void Refresh()
        {
            if (_context.SerializedObject.targetObject == null)
                return;

            _context.SerializedObject.Update();

            _indices.Clear();
            for (int i = 0; i < _array.arraySize; i++)
                _indices.Add(i);

            _list.Rebuild();
        }

        private void BindItem(VisualElement item, int index)
        {
            item.Clear();
            if (index >= _array.arraySize)
                return;

            SerializedProperty element = _array.GetArrayElementAtIndex(index);
            string label = $"Element {index}";
            item.style.paddingTop = item.style.paddingBottom = 1;

            if (_isManagedReference)
            {
                item.Add(new InspectorManagedReferenceElement(_context, element, label, _elementType));
            }
            else if (_buildElements)
            {
                Foldout foldout = InspectorBuilder.NestedFoldout(_context, element, label, _elementType);
                item.Add(foldout);

                if (_elementLabel != null)
                    DecorateHeader(foldout, index, element.Copy());
            }
            else
            {
                if (_elementLabel != null)
                    label = $"{index}   {GetElementName(element) ?? "Element"}";

                var field = new PropertyField(element, label);
                field.BindProperty(element);
                item.Add(field);
            }
        }

        /// <summary>Index badge, colour chip and the label member's value on the element's foldout header.</summary>
        private void DecorateHeader(Foldout foldout, int index, SerializedProperty element)
        {
            // Tree order puts the header toggle before any toggle in the content.
            Label text = foldout.Q<Toggle>()?.Q<Label>(className: Toggle.textUssClassName);
            if (text == null)
                return;

            VisualElement row = text.parent;
            int at = row.IndexOf(text);

            var badge = new Label(index.ToString())
            {
                style = { minWidth = 16, marginRight = 4, unityTextAlign = TextAnchor.MiddleRight, fontSize = 10, opacity = 0.5f },
            };
            row.Insert(at++, badge);

            SerializedProperty color = string.IsNullOrEmpty(_elementLabel.ColorMember) ? null : element.FindPropertyRelative(_elementLabel.ColorMember);
            VisualElement chip = null;
            if (color is { propertyType: SerializedPropertyType.Color })
            {
                chip = new VisualElement { style = { width = 12, height = 12, marginRight = 5, alignSelf = Align.Center, flexShrink = 0 } };
                IStyle s = chip.style;
                s.borderTopWidth = s.borderBottomWidth = s.borderLeftWidth = s.borderRightWidth = 1;
                s.borderTopColor = s.borderBottomColor = s.borderLeftColor = s.borderRightColor = InspectorElements.BorderColor;
                s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = 2;
                row.Insert(at, chip);
            }

            text.style.unityFontStyleAndWeight = FontStyle.Bold;

            void Refresh()
            {
                foldout.text = GetElementName(element) ?? "Element";

                if (chip != null)
                {
                    Color value = color.colorValue;
                    value.a = 1f;
                    chip.style.backgroundColor = value;
                }
            }

            Refresh();
            foldout.TrackPropertyValue(element, _ => Refresh());
        }

        /// <summary>The label member's value as text, or null when it is missing or empty.</summary>
        private string GetElementName(SerializedProperty element)
        {
            SerializedProperty member = element.FindPropertyRelative(_elementLabel.Member);
            if (member == null)
                return null;

            string name = member.propertyType switch
            {
                SerializedPropertyType.Enum => member.enumValueIndex >= 0 && member.enumValueIndex < member.enumDisplayNames.Length
                    ? member.enumDisplayNames[member.enumValueIndex]
                    : member.intValue.ToString(),
                SerializedPropertyType.String => member.stringValue,
                SerializedPropertyType.Integer => member.longValue.ToString(),
                SerializedPropertyType.Float => member.floatValue.ToString("0.###"),
                SerializedPropertyType.Boolean => member.boolValue.ToString(),
                SerializedPropertyType.ObjectReference => member.objectReferenceValue != null ? member.objectReferenceValue.name : null,
                _ => null,
            };

            return string.IsNullOrEmpty(name) ? null : name;
        }

        private void AddElement(Button button)
        {
            if (_isManagedReference)
                InspectorTypeDropdown.Show(button.worldBound, _elementType, false, InsertElement);
            else
                InsertElement(null);
        }

        private void InsertElement(Type type)
        {
            _context.SerializedObject.Update();

            int index = _array.arraySize;
            _array.arraySize++;

            // Growing the array copies the last element, which for [SerializeReference] means sharing its instance.
            if (_isManagedReference)
                _array.GetArrayElementAtIndex(index).managedReferenceValue = InspectorTypeDropdown.CreateInstance(type);

            Apply();
        }

        private void RemoveElement()
        {
            _context.SerializedObject.Update();

            int size = _array.arraySize;
            if (size == 0)
                return;

            int index = _list.selectedIndex >= 0 && _list.selectedIndex < size ? _list.selectedIndex : size - 1;
            _array.DeleteArrayElementAtIndex(index);
            Apply();
        }

        private void Apply()
        {
            _context.SerializedObject.ApplyModifiedProperties();
            Refresh();
        }

        private void List_ItemIndexChanged(int from, int to)
        {
            _context.SerializedObject.Update();
            _array.MoveArrayElement(from, to);
            Apply();
        }

        #endregion
    }
}
