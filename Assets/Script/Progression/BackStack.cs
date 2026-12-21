using System;
using System.Collections.Generic;

namespace TreadShred.Progression
{
    public sealed class BackStack
    {
        private readonly List<KeyValuePair<object, Action>> open = new List<KeyValuePair<object, Action>>();

        public int Count => open.Count;

        public void Opened(object panel, Action close)
        {
            if (panel == null || close == null)
                throw new ArgumentNullException(panel == null ? nameof(panel) : nameof(close));
            Closed(panel);
            open.Add(new KeyValuePair<object, Action>(panel, close));
        }

        public void Closed(object panel)
        {
            open.RemoveAll(entry => ReferenceEquals(entry.Key, panel));
        }

        public bool Back()
        {
            if (open.Count == 0)
                return false;
            var top = open[open.Count - 1];
            open.RemoveAt(open.Count - 1);
            top.Value();
            return true;
        }
    }
}
