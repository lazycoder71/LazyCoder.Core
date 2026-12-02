using System;

namespace LazyCoder.Inspector
{
    /// <summary>
    /// Members sharing a group path are drawn together, placed where the first of them is declared.
    /// Paths nest with '/': "Spawn/Random" is the group "Random" inside the group "Spawn", and the kind of each level
    /// comes from whichever attribute declares that exact path.
    /// </summary>
    [AttributeUsage(AttributeTargets.Field | AttributeTargets.Property | AttributeTargets.Method)]
    public abstract class PropertyGroupAttribute : Attribute
    {
        public readonly string GroupPath;

        protected PropertyGroupAttribute(string groupPath)
        {
            GroupPath = groupPath;
        }

        public string GroupName
        {
            get
            {
                int slash = GroupPath.LastIndexOf('/');
                return slash < 0 ? GroupPath : GroupPath.Substring(slash + 1);
            }
        }
    }

    /// <summary>Framed box without a header.</summary>
    public sealed class GroupAttribute : PropertyGroupAttribute
    {
        public GroupAttribute(string groupPath) : base(groupPath)
        {
        }
    }

    /// <summary>Framed box with the group name as header.</summary>
    public sealed class BoxGroupAttribute : PropertyGroupAttribute
    {
        public BoxGroupAttribute(string groupPath) : base(groupPath)
        {
        }
    }

    /// <summary>Collapsible section, closed by default; its state is kept for the editor session.</summary>
    public sealed class FoldoutGroupAttribute : PropertyGroupAttribute
    {
        public FoldoutGroupAttribute(string groupPath) : base(groupPath)
        {
        }
    }

    /// <summary>
    /// Members side by side. Width applies to this member: above 1 is pixels, between 0 and 1 a fraction of the row,
    /// 0 or below shares the remaining space.
    /// </summary>
    public sealed class HorizontalGroupAttribute : PropertyGroupAttribute
    {
        public readonly float Width;

        public HorizontalGroupAttribute(string groupPath, float width = 0f) : base(groupPath)
        {
            Width = width;
        }
    }

    /// <summary>One tab per distinct TabName, all sharing the group path.</summary>
    public sealed class TabGroupAttribute : PropertyGroupAttribute
    {
        public readonly string TabName;

        public TabGroupAttribute(string groupPath, string tabName) : base(groupPath)
        {
            TabName = tabName;
        }
    }
}
