using System;
using System.Collections;
using System.Collections.Generic;

namespace US4U67.Runtime
{
    // Stand-in for the UnityScript/JavaScript Array. Elements are stored as object.
    public class UnityScriptArray : IEnumerable
    {
        private readonly List<object> items = new List<object>();

        public UnityScriptArray() { }

        public UnityScriptArray(params object[] values)
        {
            if (values.Length == 1 && values[0] is int)
                length = (int)values[0];
            else
                items.AddRange(values);
        }

        public int length
        {
            get { return items.Count; }
            set
            {
                if (value < items.Count) items.RemoveRange(value, items.Count - value);
                while (items.Count < value) items.Add(null);
            }
        }

        public int Count { get { return items.Count; } }
        public int Length { get { return items.Count; } }

        public object this[int index]
        {
            get { return index < items.Count ? items[index] : null; }
            set
            {
                if (index >= items.Count) length = index + 1;
                items[index] = value;
            }
        }

        public int Push(object value) { items.Add(value); return items.Count; }
        public int push(object value) { return Push(value); }
        public void Add(object value) { items.Add(value); }

        public object Pop()
        {
            if (items.Count == 0) return null;
            object last = items[items.Count - 1];
            items.RemoveAt(items.Count - 1);
            return last;
        }
        public object pop() { return Pop(); }

        public object Shift()
        {
            if (items.Count == 0) return null;
            object first = items[0];
            items.RemoveAt(0);
            return first;
        }
        public object shift() { return Shift(); }

        public void Unshift(object value) { items.Insert(0, value); }
        public void unshift(object value) { Unshift(value); }

        public void RemoveAt(int index) { items.RemoveAt(index); }
        public bool Remove(object value) { return items.Remove(value); }
        public void Clear() { items.Clear(); }
        public void clear() { items.Clear(); }
        public void Reverse() { items.Reverse(); }
        public void reverse() { items.Reverse(); }
        public void Sort() { items.Sort(); }
        public void sort() { items.Sort(); }
        public string Join(string separator) { return string.Join(separator, items); }
        public string join(string separator) { return Join(separator); }
        public object[] ToBuiltin(Type type) { return items.ToArray(); }
        public object[] ToArray() { return items.ToArray(); }
        public IEnumerator GetEnumerator() { return items.GetEnumerator(); }
        public override string ToString() { return Join(","); }
    }
}
