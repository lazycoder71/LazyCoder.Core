using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace LazyCoder.Inspector.Editor
{
    /// <summary>
    /// Draws every MonoBehaviour / ScriptableObject that has no editor of its own and uses LazyCoder.Inspector
    /// attributes or [SerializeReference]. Types using neither get Unity's default inspector. Derive from it to
    /// append to the attribute-drawn inspector: call base.CreateInspectorGUI() and add to the result.
    /// </summary>
    // isFallback: any editor written for a specific type, here or in a third-party package, wins over this one.
    [CanEditMultipleObjects]
    [CustomEditor(typeof(MonoBehaviour), true, isFallback = true)]
    public class InspectorEditor : UnityEditor.Editor
    {
        public override VisualElement CreateInspectorGUI()
        {
            var root = new VisualElement();

            if (target == null || !InspectorReflection.NeedsBuilder(target.GetType()))
            {
                InspectorElement.FillDefaultInspector(root, serializedObject, this);
                return root;
            }

            InspectorBuilder.BuildRoot(root, serializedObject);
            return root;
        }

        /// <summary>
        /// Adds the members of the class/struct or [SerializeReference] value at <paramref name="property"/> to
        /// <paramref name="parent"/>, drawn by the attribute builder: for editors that lay out a list of their own but
        /// want each element drawn as usual. <paramref name="type"/> defaults to the managed reference's value type.
        /// </summary>
        public static void BuildMembers(VisualElement parent, SerializedProperty property, System.Type type = null)
        {
            type ??= property.propertyType == SerializedPropertyType.ManagedReference ? property.managedReferenceValue?.GetType() : null;
            if (type == null)
                return;

            InspectorBuilder.BuildMembers(parent, new InspectorContext(property.serializedObject), type, property.Copy());
        }
    }

    [CanEditMultipleObjects]
    [CustomEditor(typeof(ScriptableObject), true, isFallback = true)]
    internal sealed class InspectorScriptableObjectEditor : InspectorEditor
    {
    }
}
