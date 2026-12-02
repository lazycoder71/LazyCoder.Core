using System;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace LazyCoder.Inspector.Editor
{
    /// <summary>A [SerializeReference] value: foldout with its members, and a type picker on the header.</summary>
    internal sealed class InspectorManagedReferenceElement : VisualElement
    {
        private readonly InspectorContext _context;
        private readonly SerializedProperty _property;
        private readonly Type _baseType;
        private readonly Foldout _foldout;
        private readonly Button _typeButton;

        private long _referenceId;
        private string _typename;

        public InspectorManagedReferenceElement(InspectorContext context, SerializedProperty property, string label, Type declaredType)
        {
            _context = context;
            _property = property.Copy();
            _baseType = InspectorTypeDropdown.GetFieldType(_property) ?? declaredType;

            style.position = Position.Relative;

            _foldout = new Foldout { text = label, value = _property.isExpanded };
            _foldout.RegisterValueChangedCallback(e =>
            {
                if (e.target == _foldout)
                    _property.isExpanded = e.newValue;
            });

            // A sibling laid over the header rather than a child of the foldout's toggle, so clicking it does not fold.
            _typeButton = new Button(ShowTypeMenu)
            {
                style = { position = Position.Absolute, right = 0, top = 0, height = 18, maxWidth = Length.Percent(55), marginTop = 1 },
            };

            Add(_foldout);
            Add(_typeButton);

            Rebuild();

            // Fires on any change inside the value too; only a new instance (type pick, undo, paste) needs a rebuild,
            // and rebuilding on every edit would steal focus from the field being typed in.
            this.TrackPropertyValue(_property, p =>
            {
                if (p.managedReferenceId != _referenceId || p.managedReferenceFullTypename != _typename)
                    Rebuild();
            });
        }

        #region Functions -> Private

        private void Rebuild()
        {
            _referenceId = _property.managedReferenceId;
            _typename = _property.managedReferenceFullTypename;

            _foldout.Clear();

            object value = _property.managedReferenceValue;
            _typeButton.text = _property.hasMultipleDifferentValues ? "—"
                             : value == null ? "None"
                             : InspectorTypeDropdown.GetDisplayName(value.GetType(), _baseType);

            if (value == null || _property.hasMultipleDifferentValues)
                return;

            Type type = value.GetType();
            if (InspectorReflection.HasCustomDrawer(type))
            {
                var drawn = new PropertyField(_property, string.Empty);
                drawn.BindProperty(_property);
                _foldout.Add(drawn);
                return;
            }

            InspectorBuilder.BuildMembers(_foldout, _context, type, _property);
        }

        private void ShowTypeMenu() => InspectorTypeDropdown.Show(_typeButton.worldBound, _baseType, true, SetType);

        private void SetType(Type type)
        {
            SerializedObject serializedObject = _context.SerializedObject;
            serializedObject.Update();
            _property.managedReferenceValue = InspectorTypeDropdown.CreateInstance(type);
            serializedObject.ApplyModifiedProperties();
            Rebuild();
        }

        #endregion
    }
}
