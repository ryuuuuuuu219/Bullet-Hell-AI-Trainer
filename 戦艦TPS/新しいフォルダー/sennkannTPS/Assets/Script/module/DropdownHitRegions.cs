using System.Collections.Generic;
using UnityEngine;

namespace Script
{
    // Cache actual rendered button bounds, including the scroll offset and viewport clipping.
    internal sealed class DropdownHitRegions
    {
        readonly List<Rect> buttons = new List<Rect>();
        Vector2 origin;
        Rect viewport;
        int width, height;

        public void Begin()
        {
            if (Event.current.type != EventType.Repaint) return;
            buttons.Clear();
            origin = GUIUtility.GUIToScreenPoint(Vector2.zero);
            width = Screen.width;
            height = Screen.height;
        }

        Rect ToRoot(Rect local)
        {
            local.position = GUIUtility.GUIToScreenPoint(local.position) - origin;
            return local;
        }

        public bool Button(string label)
        {
            bool clicked = GUILayout.Button(label);
            if (Event.current.type == EventType.Repaint)
                buttons.Add(ToRoot(GUILayoutUtility.GetLastRect()));
            return clicked;
        }

        // Call immediately after EndScrollView, while still inside the surrounding area.
        public void EndScrollView()
        {
            if (Event.current.type == EventType.Repaint)
                viewport = ToRoot(GUILayoutUtility.GetLastRect());
        }

        public bool Contains(Vector2 position)
        {
            if (width != Screen.width || height != Screen.height || !viewport.Contains(position)) return false;
            foreach (var button in buttons)
                if (button.Contains(position)) return true;
            return false;
        }
    }
}
