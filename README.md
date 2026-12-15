<p align="center">
  <a>
    <img alt="Made With Unity" src="https://img.shields.io/badge/made%20with-Unity-57b9d3.svg?logo=Unity">
  </a>
  <a>
    <img alt="License" src="https://img.shields.io/github/license/lazycoder71/LazyCoder.Core?logo=github">
  </a>
  <a>
    <img alt="Last Commit" src="https://img.shields.io/github/last-commit/lazycoder71/LazyCoder.Core?logo=Mapbox&color=orange">
  </a>
  <a>
    <img alt="Repo Size" src="https://img.shields.io/github/repo-size/lazycoder71/LazyCoder.Core?logo=VirtualBox">
  </a>
  <a>
    <img alt="Last Release" src="https://img.shields.io/github/v/release/lazycoder71/LazyCoder.Core?include_prereleases&logo=Dropbox&color=yellow">
  </a>
</p>

# Installation

1. Open the Package Manager from Window > Package Manager.
2. Click the "+" button > Add package from git URL.
3. Enter the following URL:

```
https://github.com/lazycoder71/LazyCoder.Core.git
```

# Inspector attributes

`LazyCoder.Inspector` (`Runtime/Inspector`, drawn by `InspectorEditor` in `LazyCoder.Core.Editor`) is a UI Toolkit replacement for Alchemy with the same attribute names: `Title`, `Required`, `Button`, `ReadOnly`, `ShowIf` / `HideIf`, `LabelText`, `LabelWidth`, `AssetsOnly`, `Preview`, `InlineEditor`, `ShowInInspector`, `OnValueChanged`, `ValidateInput`, and the groups `Group`, `BoxGroup`, `FoldoutGroup`, `HorizontalGroup`, `TabGroup`. `[InlineProperty]` draws a serializable class/struct's members in place instead of under a foldout, e.g. alone in a tab. `[ListElementLabel("_member", ColorMember = "_color")]` on a list of classes/structs titles each element with its index and that field's value (and a colour chip) instead of "Element N". `[Preview(size, HideField = true)]` draws only the thumbnail, which opens the object picker on click, takes a dropped asset, and pings or clears from its right-click menu. `[SerializeReference]` fields and lists get a type picker. `InspectorEditor` is a fallback editor for every MonoBehaviour / ScriptableObject without one of its own; derive from it to append to the drawn inspector.
