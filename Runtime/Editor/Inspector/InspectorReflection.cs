using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LazyCoder.Inspector.Editor
{
    internal enum InspectorMemberKind
    {
        Field,
        Property,
        Method,
    }

    internal sealed class InspectorMember
    {
        public readonly MemberInfo Info;
        public readonly InspectorMemberKind Kind;
        public readonly Attribute[] Attributes;
        public readonly PropertyGroupAttribute Group;
        public readonly bool HasOwnAttribute;
        public readonly bool HasDrawerAttribute;

        public InspectorMember(MemberInfo info, InspectorMemberKind kind)
        {
            Info = info;
            Kind = kind;
            Attributes = info.GetCustomAttributes(true).OfType<Attribute>().ToArray();
            Group = Get<PropertyGroupAttribute>();
            HasOwnAttribute = Attributes.Any(a => a.GetType().Namespace == InspectorReflection.AttributeNamespace);

            // Unity's own PropertyAttributes ([Range], [Tooltip]...) only matter on leaf fields; anything else
            // (e.g. [MinMaxSlider]) has a drawer of its own, which must win over nested building.
            HasDrawerAttribute = Attributes.Any(a => a is PropertyAttribute && a.GetType().Namespace != "UnityEngine");
        }

        public string Name => Info.Name;
        public FieldInfo Field => Info as FieldInfo;
        public PropertyInfo Property => Info as PropertyInfo;
        public MethodInfo Method => Info as MethodInfo;

        public Type ValueType => Info switch
        {
            FieldInfo f => f.FieldType,
            PropertyInfo p => p.PropertyType,
            _ => null,
        };

        public bool IsStatic => Info switch
        {
            FieldInfo f => f.IsStatic,
            PropertyInfo p => (p.GetMethod ?? p.SetMethod).IsStatic,
            MethodInfo m => m.IsStatic,
            _ => false,
        };

        public bool CanWrite => Info switch
        {
            FieldInfo f => !f.IsInitOnly && !f.IsLiteral,
            PropertyInfo p => p.SetMethod != null,
            _ => false,
        };

        public bool IsSerializeReference => Field != null && Field.IsDefined(typeof(SerializeReference), true);

        public T Get<T>() where T : Attribute
        {
            foreach (Attribute attribute in Attributes)
                if (attribute is T match)
                    return match;
            return null;
        }

        public IEnumerable<T> GetAll<T>() where T : Attribute => Attributes.OfType<T>();

        public bool Has<T>() where T : Attribute => Get<T>() != null;

        public object GetValue(object owner) => Info switch
        {
            FieldInfo f => f.GetValue(owner),
            PropertyInfo p => p.GetValue(owner),
            _ => null,
        };

        public void SetValue(object owner, object value)
        {
            switch (Info)
            {
                case FieldInfo f: f.SetValue(owner, value); break;
                case PropertyInfo p: p.SetValue(owner, value); break;
            }
        }
    }

    internal static class InspectorReflection
    {
        public const string AttributeNamespace = "LazyCoder.Inspector";

        private const BindingFlags DeclaredFlags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public |
                                                   BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        private static readonly Dictionary<Type, InspectorMember[]> s_members = new();
        private static readonly Dictionary<Type, bool> s_needsBuilder = new();
        private static readonly Dictionary<Type, bool> s_hasDrawer = new();
        private static List<(Type type, bool useForChildren)> s_drawers;

        #region Functions -> Public

        /// <summary>
        /// Fields of the whole hierarchy (base first, like Unity's default inspector), then [ShowInInspector]
        /// properties, then [Button] methods. Overrides replace the base member in place.
        /// </summary>
        public static InspectorMember[] GetMembers(Type type)
        {
            if (s_members.TryGetValue(type, out InspectorMember[] cached))
                return cached;

            var hierarchy = new List<Type>();
            for (Type t = type; t != null && !IsStopType(t); t = t.BaseType)
                hierarchy.Insert(0, t);

            var fields = new List<InspectorMember>();
            var properties = new List<InspectorMember>();
            var methods = new List<InspectorMember>();

            foreach (Type t in hierarchy)
            {
                foreach (FieldInfo field in t.GetFields(DeclaredFlags).OrderBy(f => f.MetadataToken))
                {
                    if (field.IsDefined(typeof(HideInInspector), true))
                        continue;

                    bool show = field.IsDefined(typeof(ShowInInspectorAttribute), true);
                    if (show || IsSerializable(field))
                        fields.Add(new InspectorMember(field, InspectorMemberKind.Field));
                }

                foreach (PropertyInfo property in t.GetProperties(DeclaredFlags).OrderBy(p => p.MetadataToken))
                {
                    if (property.GetMethod != null && property.GetIndexParameters().Length == 0 &&
                        property.IsDefined(typeof(ShowInInspectorAttribute), true))
                        AddOrReplace(properties, new InspectorMember(property, InspectorMemberKind.Property));
                }

                foreach (MethodInfo method in t.GetMethods(DeclaredFlags).OrderBy(m => m.MetadataToken))
                {
                    if (method.IsDefined(typeof(ButtonAttribute), true) && !method.IsGenericMethodDefinition)
                        AddOrReplace(methods, new InspectorMember(method, InspectorMemberKind.Method));
                }
            }

            InspectorMember[] members = fields.Concat(properties).Concat(methods).ToArray();
            s_members[type] = members;
            return members;
        }

        /// <summary>Whether drawing this type takes the custom builder rather than Unity's default inspector.</summary>
        public static bool NeedsBuilder(Type type)
        {
            if (type == null)
                return false;

            if (s_needsBuilder.TryGetValue(type, out bool cached))
                return cached;

            // Guards self-referencing types; a cycle is resolved as "no" on the inner visit.
            s_needsBuilder[type] = false;

            bool needs = false;
            foreach (InspectorMember member in GetMembers(type))
            {
                if (member.HasOwnAttribute)
                {
                    needs = true;
                    break;
                }

                if (member.Kind != InspectorMemberKind.Field)
                    continue;

                if (member.IsSerializeReference)
                {
                    needs = true;
                    break;
                }

                Type valueType = GetElementType(member.ValueType) ?? member.ValueType;
                if (CanNest(valueType) && NeedsBuilder(valueType))
                {
                    needs = true;
                    break;
                }
            }

            s_needsBuilder[type] = needs;
            return needs;
        }

        /// <summary>A serializable class/struct field the builder may expand itself instead of PropertyField.</summary>
        public static bool CanNest(Type type)
        {
            if (type == null || type.IsPrimitive || type.IsEnum || type == typeof(string))
                return false;

            if (typeof(Object).IsAssignableFrom(type))
                return false;

            string ns = type.Namespace ?? string.Empty;
            if (ns.StartsWith("UnityEngine") || ns.StartsWith("System"))
                return false;

            return !HasCustomDrawer(type);
        }

        public static bool NeedsNestedBuild(InspectorMember member) =>
            !member.HasDrawerAttribute && CanNest(member.ValueType) && NeedsBuilder(member.ValueType);

        public static bool NeedsCustomList(InspectorMember member)
        {
            if (member.IsSerializeReference)
                return true;

            Type element = GetElementType(member.ValueType);
            return !member.HasDrawerAttribute && CanNest(element) &&
                   (NeedsBuilder(element) || member.Has<ListElementLabelAttribute>());
        }

        public static Type GetElementType(Type type)
        {
            if (type == null)
                return null;

            if (type.IsArray)
                return type.GetElementType();

            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>))
                return type.GetGenericArguments()[0];

            return null;
        }

        public static bool HasCustomDrawer(Type type)
        {
            if (type == null)
                return false;

            if (s_hasDrawer.TryGetValue(type, out bool cached))
                return cached;

            EnsureDrawers();

            bool found = false;
            foreach ((Type drawn, bool children) in s_drawers)
            {
                if (drawn == type ||
                    (type.IsGenericType && drawn == type.GetGenericTypeDefinition()) ||
                    (children && drawn.IsAssignableFrom(type)))
                {
                    found = true;
                    break;
                }
            }

            s_hasDrawer[type] = found;
            return found;
        }

        /// <summary>Walks a SerializedProperty path ("a.list.Array.data[2].b") through the live objects.</summary>
        public static object GetValueAtPath(object root, string path)
        {
            if (string.IsNullOrEmpty(path))
                return root;

            object current = root;
            foreach (string part in path.Replace(".Array.data[", "[").Split('.'))
            {
                if (current == null)
                    return null;

                int bracket = part.IndexOf('[');
                if (bracket < 0)
                {
                    current = GetFieldValue(current, part);
                    continue;
                }

                current = GetFieldValue(current, part.Substring(0, bracket));
                int index = int.Parse(part.Substring(bracket + 1, part.Length - bracket - 2));
                current = current is IList list && index >= 0 && index < list.Count ? list[index] : null;
            }

            return current;
        }

        /// <summary>
        /// Reads a bool field, property or method on the owner. A method may take one argument, which receives
        /// <paramref name="argument"/>. Anything unresolved or throwing yields <paramref name="fallback"/>.
        /// </summary>
        public static bool EvaluateCondition(object owner, string name, object argument, bool fallback)
        {
            if (owner == null || string.IsNullOrEmpty(name))
                return fallback;

            try
            {
                Type type = owner.GetType();

                MethodInfo method = FindMethod(type, name);
                if (method != null)
                {
                    object result = method.GetParameters().Length switch
                    {
                        0 => method.Invoke(owner, null),
                        1 => method.Invoke(owner, new[] { argument }),
                        _ => null,
                    };
                    return result is bool b ? b : fallback;
                }

                object value = FindField(type, name)?.GetValue(owner) ?? FindProperty(type, name)?.GetValue(owner);
                return value is bool v ? v : fallback;
            }
            catch
            {
                return fallback;
            }
        }

        /// <summary>Calls the named method, passing <paramref name="argument"/> if it takes one parameter.</summary>
        public static void InvokeCallback(object owner, string name, object argument)
        {
            if (owner == null)
                return;

            MethodInfo method = FindMethod(owner.GetType(), name);
            if (method == null)
            {
                Debug.LogWarning($"[Inspector] {owner.GetType().Name} has no method '{name}'.");
                return;
            }

            object[] args = method.GetParameters().Length == 1 ? new[] { argument } : null;
            Invoke(method, owner, args);
        }

        public static void Invoke(MethodInfo method, object owner, object[] args)
        {
            try
            {
                method.Invoke(owner, args);
            }
            catch (TargetInvocationException e)
            {
                Debug.LogException(e.InnerException ?? e);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        public static object[] GetDefaultArguments(MethodInfo method) =>
            method.GetParameters()
                  .Select(p => p.HasDefaultValue ? p.DefaultValue
                              : p.ParameterType.IsValueType ? Activator.CreateInstance(p.ParameterType)
                              : null)
                  .ToArray();

        #endregion

        #region Functions -> Private

        private static bool IsStopType(Type type) =>
            type == typeof(object) || type == typeof(Object) || type == typeof(MonoBehaviour) ||
            type == typeof(ScriptableObject) || type == typeof(Behaviour) || type == typeof(Component);

        private static bool IsSerializable(FieldInfo field)
        {
            if (field.IsStatic || field.IsInitOnly || field.IsLiteral || field.IsNotSerialized)
                return false;

            return field.IsPublic || field.IsDefined(typeof(SerializeField), true) ||
                   field.IsDefined(typeof(SerializeReference), true);
        }

        private static void AddOrReplace(List<InspectorMember> list, InspectorMember member)
        {
            int index = list.FindIndex(m => m.Name == member.Name);
            if (index >= 0)
                list[index] = member;
            else
                list.Add(member);
        }

        private static object GetFieldValue(object owner, string name) => FindField(owner.GetType(), name)?.GetValue(owner);

        private static FieldInfo FindField(Type type, string name)
        {
            for (Type t = type; t != null; t = t.BaseType)
            {
                FieldInfo field = t.GetField(name, DeclaredFlags);
                if (field != null)
                    return field;
            }

            return null;
        }

        private static PropertyInfo FindProperty(Type type, string name)
        {
            for (Type t = type; t != null; t = t.BaseType)
            {
                PropertyInfo property = t.GetProperty(name, DeclaredFlags);
                if (property != null)
                    return property;
            }

            return null;
        }

        private static MethodInfo FindMethod(Type type, string name)
        {
            for (Type t = type; t != null; t = t.BaseType)
            {
                MethodInfo method = t.GetMethods(DeclaredFlags).FirstOrDefault(m => m.Name == name && m.GetParameters().Length <= 1);
                if (method != null)
                    return method;
            }

            return null;
        }

        // CustomPropertyDrawer keeps its target type in private fields; reading them is the only way to know
        // whether Unity would draw a type itself, short of the internal ScriptAttributeUtility.
        private static void EnsureDrawers()
        {
            if (s_drawers != null)
                return;

            s_drawers = new List<(Type, bool)>();

            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            FieldInfo typeField = typeof(CustomPropertyDrawer).GetField("m_Type", flags);
            FieldInfo childrenField = typeof(CustomPropertyDrawer).GetField("m_UseForChildren", flags);
            if (typeField == null || childrenField == null)
                return;

            foreach (Type drawer in TypeCache.GetTypesWithAttribute<CustomPropertyDrawer>())
            {
                foreach (CustomPropertyDrawer attribute in drawer.GetCustomAttributes<CustomPropertyDrawer>(false))
                {
                    if (typeField.GetValue(attribute) is Type drawn && !typeof(PropertyAttribute).IsAssignableFrom(drawn))
                        s_drawers.Add((drawn, (bool)childrenField.GetValue(attribute)));
                }
            }
        }

        #endregion
    }
}
