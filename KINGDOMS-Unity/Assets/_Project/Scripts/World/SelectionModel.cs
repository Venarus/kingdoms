using System;
using System.Collections.Generic;

namespace Kingdoms.Presentation
{
    /// <summary>Ids of the selected units or buildings, in selection order.</summary>
    public sealed class SelectionModel
    {
        private readonly List<int> ids = new List<int>();

        public event Action Changed;

        public IReadOnlyList<int> Ids => ids;

        public bool Contains(int id)
        {
            return ids.Contains(id);
        }

        /// <summary>Plain click or box: the new set replaces the old one.</summary>
        public void Replace(IEnumerable<int> selected)
        {
            ids.Clear();
            foreach (int id in selected)
            {
                if (!ids.Contains(id)) ids.Add(id);
            }
            Changed?.Invoke();
        }

        /// <summary>Click with Shift: adds or removes one entry.</summary>
        public void Toggle(int id)
        {
            if (!ids.Remove(id)) ids.Add(id);
            Changed?.Invoke();
        }

        /// <summary>Call when units die or buildings fall.</summary>
        public void Forget(int id)
        {
            if (ids.Remove(id)) Changed?.Invoke();
        }
    }
}
