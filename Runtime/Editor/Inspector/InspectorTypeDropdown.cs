using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LazyCoder.Inspector.Editor
{
    /// <summary>Searchable list of the concrete [Serializable] types a [SerializeReference] field can hold.</summary>
    internal sealed class InspectorTypeDropdown : AdvancedDropdown
    {
        private static readonly Dictionary<Type, Type[]> s_candidates = new();

        private readonly Type _baseType;
        private readonly bool _includeNone;
        private readonly Action<Type> _onSelected;

        private InspectorTypeDropdown(Type baseType, bool includeNone, Action<Type> onSelected) : base(new AdvancedDropdownState())
        {
            _baseType = baseType;
            _includeNone = includeNone;
            _onSelected = onSelected;
            minimumSize = new Vector2(240f, 300f);
        }

        #region Functions -> Public

        public static void Show(Rect rect, Type baseType, bool includeNone, Action<Type> onSelected)
        {
            if (baseType == null)
            {
                Debug.LogWarning("[Inspector] Could not resolve the field type of this [SerializeReference].");
                return;
            }

            new InspectorTypeDropdown(baseType, includeNone, onSelected).Show(rect);
        }

        /// <summary>
        /// Type name without the base type's name as prefix, so AnimationSequenceStepTransformMove reads "Transform Move"
        /// under AnimationSequenceStep.
        /// </summary>
        public static string GetDisplayName(Type type, Type baseType)
        {
            string name = type.Name;
            int tick = name.IndexOf('`');
            if (tick >= 0)
                name = name.Substring(0, tick);

            if (baseType != null && baseType != type && name.Length > baseType.Name.Length && name.StartsWith(baseType.Name))
                name = name.Substring(baseType.Name.Length);

            return ObjectNames.NicifyVariableName(name);
        }

        /// <summary>Parses SerializedProperty.managedReferenceFieldTypename ("Assembly Namespace.Outer/Inner").</summary>
        public static Type GetFieldType(SerializedProperty property)
        {
            string typename = property.managedReferenceFieldTypename;
            if (string.IsNullOrEmpty(typename))
                return null;

            int space = typename.IndexOf(' ');
            if (space < 0)
                return null;

            string assembly = typename.Substring(0, space);
            string fullName = typename.Substring(space + 1).Replace('/', '+');
            return Type.GetType($"{fullName}, {assembly}");
        }

        public static object CreateInstance(Type type)
        {
            if (type == null)
                return null;

            try
            {
                return Activator.CreateInstance(type, true);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                return null;
            }
        }

        #endregion

        #region AdvancedDropdown

        protected override AdvancedDropdownItem BuildRoot()
        {
            var root = new AdvancedDropdownItem(ObjectNames.NicifyVariableName(_baseType.Name));

            if (_includeNone)
                root.AddChild(new Item("None", null));

            foreach (Type type in GetCandidates(_baseType))
                root.AddChild(new Item(GetDisplayName(type, _baseType), type));

            return root;
        }

        protected override void ItemSelected(AdvancedDropdownItem item)
        {
            if (item is Item typed)
                _onSelected?.Invoke(typed.Type);
        }

        #endregion

        #region Functions -> Private

        private static Type[] GetCandidates(Type baseType)
        {
            if (s_candidates.TryGetValue(baseType, out Type[] cached))
                return cached;

            Type[] types = TypeCache.GetTypesDerivedFrom(baseType)
                                    .Prepend(baseType)
                                    .Where(IsCandidate)
                                    .Distinct()
                                    .OrderBy(t => GetDisplayName(t, baseType))
                                    .ToArray();

            s_candidates[baseType] = types;
            return types;
        }

        private static bool IsCandidate(Type type)
        {
            if (type.IsAbstract || type.IsInterface || type.ContainsGenericParameters)
                return false;

            if (typeof(Object).IsAssignableFrom(type) || !type.IsSerializable)
                return false;

            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            return type.IsValueType || type.GetConstructor(flags, null, Type.EmptyTypes, null) != null;
        }

        #endregion

        private sealed class Item : AdvancedDropdownItem
        {
            public readonly Type Type;

            public Item(string name, Type type) : base(name)
            {
                Type = type;
            }
        }
    }
}
