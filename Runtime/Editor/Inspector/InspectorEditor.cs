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
    }

    [CanEditMultipleObjects]
    [CustomEditor(typeof(ScriptableObject), true, isFallback = true)]
    internal sealed class InspectorScriptableObjectEditor : InspectorEditor
    {
    }
}
