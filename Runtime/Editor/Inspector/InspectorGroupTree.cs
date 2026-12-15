using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace LazyCoder.Inspector.Editor
{
    /// <summary>
    /// Builds group containers lazily, so each group lands where its first member is declared. One tree per
    /// BuildMembers call: groups never span a nested object.
    /// </summary>
    internal sealed class InspectorGroupTree
    {
        private readonly VisualElement _root;
        private readonly Type _ownerType;
        private readonly Dictionary<string, PropertyGroupAttribute> _declared = new();
        private readonly Dictionary<string, Node> _nodes = new();

        public InspectorGroupTree(VisualElement root, Type ownerType, IEnumerable<InspectorMember> members)
        {
            _root = root;
            _ownerType = ownerType;

            foreach (InspectorMember member in members)
                if (member.Group != null)
                    _declared.TryAdd(member.Group.GroupPath, member.Group);
        }

        public void Add(InspectorMember member, VisualElement element)
        {
            if (member.Group == null)
            {
                _root.Add(element);
                return;
            }

            GetNode(member.Group.GroupPath).Add(element, member.Group, member);
        }

        private Node GetNode(string path)
        {
            if (_nodes.TryGetValue(path, out Node node))
                return node;

            _declared.TryGetValue(path, out PropertyGroupAttribute attribute);
            node = new Node(attribute, path, $"LazyCoder.Inspector.{_ownerType.FullName}.{path}");

            int slash = path.LastIndexOf('/');
            if (slash < 0)
                _root.Add(node.Element);
            else
                GetNode(path.Substring(0, slash)).Add(node.Element, attribute, null);

            _nodes[path] = node;
            return node;
        }

        private sealed class Node
        {
            public readonly VisualElement Element;

            private readonly VisualElement _content;
            private readonly bool _horizontal;
            private readonly string _stateKey;

            private readonly VisualElement _tabHeader;
            private readonly List<(string name, Button button, VisualElement page)> _tabs;

            public Node(PropertyGroupAttribute attribute, string path, string stateKey)
            {
                _stateKey = stateKey;
                string name = attribute?.GroupName ?? path.Substring(path.LastIndexOf('/') + 1);

                switch (attribute)
                {
                    case HorizontalGroupAttribute:
                        _horizontal = true;
                        Element = _content = new VisualElement { style = { flexDirection = FlexDirection.Row, marginTop = 1, marginBottom = 1 } };
                        break;

                    case FoldoutGroupAttribute:
                        var foldout = new Foldout { text = name, value = SessionState.GetBool(stateKey, false) };
                        foldout.RegisterValueChangedCallback(e =>
                        {
                            if (e.target == foldout)
                                SessionState.SetBool(stateKey, e.newValue);
                        });
                        InspectorElements.StyleBox(foldout);
                        Element = _content = foldout;
                        break;

                    case BoxGroupAttribute:
                        Element = _content = new VisualElement();
                        InspectorElements.StyleBox(Element);
                        Element.Add(new Label(name) { style = { unityFontStyleAndWeight = FontStyle.Bold, marginBottom = 2 } });
                        break;

                    case TabGroupAttribute:
                        Element = new VisualElement();
                        InspectorElements.StyleBox(Element);
                        // Bleeds over the box padding so the strip and its divider run edge to edge.
                        _tabHeader = new VisualElement
                        {
                            style =
                            {
                                flexDirection = FlexDirection.Row,
                                marginTop = -3, marginLeft = -5, marginRight = -5, marginBottom = 4,
                                borderBottomWidth = 1, borderBottomColor = InspectorElements.BorderColor,
                            },
                        };
                        _content = new VisualElement();
                        _tabs = new List<(string, Button, VisualElement)>();
                        Element.Add(_tabHeader);
                        Element.Add(_content);
                        break;

                    case GroupAttribute:
                        Element = _content = new VisualElement();
                        InspectorElements.StyleBox(Element);
                        break;

                    default:
                        // A parent path nobody declared, e.g. "A" for a lone "A/B": a plain pass-through container.
                        Element = _content = new VisualElement();
                        break;
                }
            }

            /// <param name="memberAttribute">The child's own group attribute, for its tab name or horizontal width.</param>
            /// <param name="member">The member, or null when the child is a nested group.</param>
            public void Add(VisualElement child, PropertyGroupAttribute memberAttribute, InspectorMember member)
            {
                if (_tabs != null)
                {
                    string tab = (memberAttribute as TabGroupAttribute)?.TabName ?? "Default";
                    GetTab(tab).Add(child);
                    return;
                }

                _content.Add(child);

                if (!_horizontal)
                    return;

                float width = (memberAttribute as HorizontalGroupAttribute)?.Width ?? 0f;
                ApplyHorizontalWidth(child, width);

                // Aligned labels are sized for a full-width row; side by side they would eat most of each cell.
                if (member != null && !member.Has<LabelWidthAttribute>())
                    InspectorElements.SetLabelWidth(child, -1f);
            }

            private static void ApplyHorizontalWidth(VisualElement child, float width)
            {
                child.style.minWidth = 0;
                child.style.marginRight = 2;

                if (width > 1f)
                {
                    child.style.width = width;
                    child.style.flexShrink = 0;
                }
                else if (width > 0f)
                {
                    child.style.width = Length.Percent(width * 100f);
                    child.style.flexShrink = 0;
                }
                else
                {
                    child.style.flexGrow = 1;
                    child.style.flexShrink = 1;
                    child.style.flexBasis = 0;
                }
            }

            private VisualElement GetTab(string name)
            {
                foreach ((string tabName, Button _, VisualElement page) in _tabs)
                    if (tabName == name)
                        return page;

                int index = _tabs.Count;
                var newPage = new VisualElement();
                var button = new Button(() => SelectTab(index)) { text = name };
                StyleTabButton(button);
                button.RegisterCallback<PointerEnterEvent>(_ => SetTabHover(button, true));
                button.RegisterCallback<PointerLeaveEvent>(_ => SetTabHover(button, false));

                _tabHeader.Add(button);
                _content.Add(newPage);
                _tabs.Add((name, button, newPage));

                SelectTab(SessionState.GetInt(_stateKey, 0), false);
                return newPage;
            }

            private void SelectTab(int index, bool save = true)
            {
                index = Mathf.Clamp(index, 0, _tabs.Count - 1);
                if (save)
                    SessionState.SetInt(_stateKey, index);

                for (int i = 0; i < _tabs.Count; i++)
                {
                    bool active = i == index;
                    Button button = _tabs[i].button;

                    _tabs[i].page.style.display = active ? DisplayStyle.Flex : DisplayStyle.None;
                    button.userData = active;
                    button.style.unityFontStyleAndWeight = active ? FontStyle.Bold : FontStyle.Normal;
                    button.style.opacity = active ? 1f : 0.6f;
                    button.style.borderBottomColor = active ? InspectorElements.AccentColor : Color.clear;
                    button.style.backgroundColor = active ? TabActiveColor : Color.clear;
                }
            }

            private static Color TabActiveColor => EditorGUIUtility.isProSkin ? new Color(1f, 1f, 1f, 0.06f) : new Color(0f, 0f, 0f, 0.06f);
            private static Color TabHoverColor => EditorGUIUtility.isProSkin ? new Color(1f, 1f, 1f, 0.03f) : new Color(0f, 0f, 0f, 0.03f);

            /// <summary>Strips the button look down to a flat tab; inline styles beat the button USS, :hover included.</summary>
            private static void StyleTabButton(Button button)
            {
                IStyle s = button.style;
                s.flexGrow = 1;
                s.flexBasis = 0;
                s.height = 22;
                s.marginLeft = s.marginRight = s.marginTop = s.marginBottom = 0;
                s.paddingLeft = s.paddingRight = 4;
                s.borderTopWidth = s.borderLeftWidth = s.borderRightWidth = 0;
                s.borderBottomWidth = 2;
                s.borderTopLeftRadius = s.borderTopRightRadius = 3;
                s.borderBottomLeftRadius = s.borderBottomRightRadius = 0;
                s.backgroundColor = Color.clear;
            }

            private static void SetTabHover(Button button, bool hover)
            {
                if (button.userData is true)
                    return;

                button.style.backgroundColor = hover ? TabHoverColor : Color.clear;
                button.style.opacity = hover ? 0.85f : 0.6f;
            }
        }
    }
}
