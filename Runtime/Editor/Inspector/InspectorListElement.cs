using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.UIElements;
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
        private readonly ListView _list;
        private readonly List<int> _indices = new();

        public InspectorListElement(InspectorContext context, SerializedProperty array, string label, Type elementType, bool isManagedReference)
        {
            _context = context;
            _array = array.Copy();
            _elementType = elementType;
            _isManagedReference = isManagedReference;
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

            if (_isManagedReference)
            {
                item.Add(new InspectorManagedReferenceElement(_context, element, label, _elementType));
            }
            else if (_buildElements)
            {
                item.Add(InspectorBuilder.NestedFoldout(_context, element, label, _elementType));
            }
            else
            {
                var field = new PropertyField(element, label);
                field.BindProperty(element);
                item.Add(field);
            }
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
