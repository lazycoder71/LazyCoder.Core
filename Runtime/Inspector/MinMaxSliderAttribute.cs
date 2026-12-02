using UnityEngine;

namespace LazyCoder.Core
{
    // A Vector2 / Vector2Int edited as a range on a slider (x = min, y = max). Unlike the LazyCoder.Inspector attributes it is a
    // PropertyAttribute with a plain PropertyDrawer (MinMaxSliderDrawer in LazyCoder.Core.Editor), drawn whichever inspector is in use.
    public class MinMaxSliderAttribute : PropertyAttribute
    {
        public readonly float Min;
        public readonly float Max;

        // Kept for the Odin call sites: the number fields are always shown, so the exact range stays editable.
        public bool ShowFields { get; set; }

        public MinMaxSliderAttribute(float min, float max, bool showFields = false)
        {
            Min = min;
            Max = max;
            ShowFields = showFields;
        }
    }
}
