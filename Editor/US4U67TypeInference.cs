using System.Collections.Generic;
using System.Text;

namespace US4U67.Editor
{
    public static partial class US4U67Transpiler
    {
        // Guesses types that UnityScript did not require you to write.
        private sealed partial class Job
        {
            private readonly Dictionary<string, string> guesses = new Dictionary<string, string>();
            private readonly List<int[]> functions = new List<int[]>(); // name index, last index
            private readonly Dictionary<string, string[]> properties = new Dictionary<string, string[]>(); // type, get, set

            private static readonly Dictionary<string, string> Known = new Dictionary<string, string>
            {
                { "Time.deltaTime", "float" }, { "Time.time", "float" }, { "Time.fixedDeltaTime", "float" },
                { "Input.GetAxis", "float" }, { "Input.GetAxisRaw", "float" }, { "Input.GetKey", "bool" },
                { "Input.GetKeyDown", "bool" }, { "Input.GetKeyUp", "bool" }, { "Input.GetButton", "bool" },
                { "Input.GetButtonDown", "bool" }, { "Input.GetMouseButton", "bool" },
                { "Input.GetMouseButtonDown", "bool" }, { "Input.mousePosition", "Vector3" },
                { "GameObject.Find", "GameObject" }, { "GameObject.FindWithTag", "GameObject" },
                { "Vector3.Distance", "float" }, { "Vector3.zero", "Vector3" }, { "Vector3.up", "Vector3" },
                { "Vector3.forward", "Vector3" }, { "Vector3.Lerp", "Vector3" }, { "Quaternion.identity", "Quaternion" },
                { "Mathf.FloorToInt", "int" }, { "Mathf.RoundToInt", "int" }, { "Mathf.CeilToInt", "int" },
                { "Mathf.Sin", "float" }, { "Mathf.Cos", "float" }, { "Mathf.Lerp", "float" }, { "Mathf.Floor", "float" },
                { "Mathf.Sqrt", "float" }, { "Mathf.PI", "float" }, { "Random.value", "float" }
            };

            private static readonly Dictionary<string, string> Members = new Dictionary<string, string>
            {
                { "position", "Vector3" }, { "localPosition", "Vector3" }, { "localScale", "Vector3" },
                { "eulerAngles", "Vector3" }, { "forward", "Vector3" }, { "rotation", "Quaternion" },
                { "transform", "Transform" }, { "gameObject", "GameObject" }, { "name", "string" }, { "tag", "string" },
                { "magnitude", "float" }, { "length", "int" }, { "Length", "int" }, { "Count", "int" }
            };

            private void InferTypes()
            {
                for (int i = 0; i + 1 < t.Count; i++)
                {
                    if (t[i].Source != "function") continue;
                    int name = i + 1;
                    if (t[name].Source == "get" || t[name].Source == "set") name++;
                    if (t[name].Kind != Kind.Id) continue;
                    int j = name, depth = 0;
                    while (j < t.Count - 1 && t[j].Source != "{") j++;
                    for (; j < t.Count - 1; j++)
                        if (t[j].Source == "{") depth++;
                        else if (t[j].Source == "}" && --depth == 0) break;
                    functions.Add(new[] { name, j });
                }

                // Several rounds, so that a guess can feed the next one.
                for (int round = 0; round < 3; round++)
                {
                    for (int i = 0; i + 1 < t.Count; i++)
                    {
                        Token k = t[i];
                        if (k.Source == "var" && t[i + 1].Kind == Kind.Id)
                        {
                            if (t[i + 2].Source == ":") Set(Key(i + 1, t[i + 1].Source), TypeAt(i + 3), true);
                            else if (t[i + 2].Source == "=") Set(Key(i + 1, t[i + 1].Source), Evaluate(i + 3, End(i + 3)), false);
                        }
                        else if (k.Kind == Kind.Id && t[i + 1].Source == "=" && (i == 0 || (t[i - 1].Source != "." && t[i - 1].Source != "var")))
                            Set(Key(i, k.Source), Evaluate(i + 2, End(i + 2)), false);
                        else if (k.Source == "return" && !t[i + 1].Trivia.Contains("\n"))
                        {
                            int[] f = Enclosing(i);
                            if (f != null) Set("()" + t[f[0]].Source, Evaluate(i + 1, End(i + 1)), false);
                        }
                    }
                    foreach (int[] f in functions)
                        GuessParameters(f);
                }
            }

            // Parameter types come from the declaration or from the calls made in this file.
            private void GuessParameters(int[] f)
            {
                var names = new List<string>();
                for (int i = f[0] + 2; i < t.Count && t[i].Source != ")"; i++)
                    if (t[i - 1].Source == "(" || t[i - 1].Source == ",")
                    {
                        names.Add(t[i].Source);
                        if (t[i + 1].Source == ":") Set(f[0] + ":" + t[i].Source, TypeAt(i + 2), true);
                    }

                for (int i = 1; i + 1 < t.Count; i++)
                {
                    if (t[i].Source != t[f[0]].Source || t[i + 1].Source != "(" || t[i - 1].Source == "function" || i == f[0]) continue;
                    int start = i + 2, index = 0;
                    while (start < t.Count && t[start].Source != ")" && index < names.Count)
                    {
                        int end = End(start);
                        Set(f[0] + ":" + names[index++], Evaluate(start, end), false);
                        if (t[end].Source != ",") break;
                        start = end + 1;
                    }
                }
            }

            private string TypeAt(int i)
            {
                string s = t[i].Source;
                if (s == "boolean") s = "bool";
                if (s == "String") s = "string";
                if (t[i + 1].Source == "[" && t[i + 2].Source == "]") s += "[]";
                return s == "Array" || s == "Function" ? null : s;
            }

            private int[] Enclosing(int i)
            {
                foreach (int[] f in functions)
                    if (i > f[0] && i <= f[1]) return f;
                return null;
            }

            private string Key(int at, string name)
            {
                int[] f = Enclosing(at);
                if (f != null)
                {
                    for (int i = f[0]; i < f[1]; i++)
                        if (t[i].Source == name && (t[i - 1].Source == "var" || t[i + 1].Source == ":"))
                            return f[0] + ":" + name;
                    if (guesses.ContainsKey(f[0] + ":" + name)) return f[0] + ":" + name;
                }
                return ":" + name;
            }

            private void Set(string key, string type, bool declaredType)
            {
                if (type == null) return;
                string old;
                if (!guesses.TryGetValue(key, out old) || declaredType) guesses[key] = type;
                // Parameters and return values called with 1 and 2.5 become float.
                else if (old == "int" && type == "float" && key[0] != ':') guesses[key] = type;
            }

            // Type guessed for a name at the current position, or null.
            private string Inferred(string name)
            {
                string type;
                if (name.StartsWith("()")) return guesses.TryGetValue(name, out type) ? type : null;
                int[] f = Enclosing(p > 0 ? p - 1 : 0);
                if (f != null && guesses.TryGetValue(f[0] + ":" + name, out type)) return type;
                return guesses.TryGetValue(":" + name, out type) ? type : null;
            }

            // Index of the token that ends the expression starting at 'i'.
            private int End(int i)
            {
                int depth = 0;
                for (int j = i; j < t.Count - 1; j++)
                {
                    string s = t[j].Source;
                    if (depth == 0 && (s == ";" || s == "," || s == ")" || s == "]" || s == "}" ||
                        j > i && t[j].Trivia.Contains("\n") && !Continues(t[j - 1], t[j]))) return j;
                    if (s == "(" || s == "[" || s == "{") depth++;
                    else if (s == ")" || s == "]" || s == "}") depth--;
                }
                return t.Count - 1;
            }

            private string Evaluate(int from, int to)
            {
                if (from >= to) return null;
                var terms = new List<string>();
                int depth = 0, start = from;
                for (int i = from; i < to; i++)
                {
                    string s = t[i].Source;
                    if (s == "(" || s == "[") depth++;
                    else if (s == ")" || s == "]") depth--;
                    else if (depth == 0)
                    {
                        if (s == "==" || s == "!=" || s == "<=" || s == "&&" || s == "||") return "bool";
                        if ((s == "<" || s == ">") && i > from && t[i - 1].Source != "." && t[i - 1].Source != "GetComponent") return "bool";
                        if (s == "?") return null;
                        if (i > start && (s == "+" || s == "-" || s == "*" || s == "/" || s == "%"))
                        {
                            terms.Add(Term(start, i));
                            start = i + 1;
                        }
                    }
                }
                terms.Add(Term(start, to));
                if (terms.Contains("string")) return "string";
                if (terms.Contains(null)) return null;
                foreach (string v in new[] { "Vector3", "Vector2" })
                    if (terms.Contains(v)) return v;
                if (terms.Contains("float")) return "float";
                return terms[0];
            }

            private string Term(int i, int to)
            {
                if (i >= to) return null;
                Token k = t[i];
                if (k.Source == "!") return "bool";
                if (k.Source == "-") return Term(i + 1, to);
                if (k.Source == "(") return Evaluate(i + 1, to - 1);

                string type = null;
                int next = i + 1;
                if (k.Kind == Kind.Number)
                    type = k.Source.StartsWith("0x") || k.Source.IndexOfAny(new[] { '.', 'e', 'f', 'F' }) < 0 ? "int" : "float";
                else if (k.Kind == Kind.String) type = "string";
                else if (k.Source == "true" || k.Source == "false") type = "bool";
                else if (k.Source == "new")
                    return i + 2 < to && t[i + 2].Source == "(" ? t[i + 1].Source : null;
                else if (k.Source == "Vector3" && i + 1 < to && t[i + 1].Source == "(") return "Vector3";
                else if (k.Source == "Vector2" && i + 1 < to && t[i + 1].Source == "(") return "Vector2";
                else if (k.Source == "GetComponent" && i + 2 < to && t[i + 1].Source == "(") return t[i + 2].Source.Trim('"');
                else if (i + 2 < to && t[i + 1].Source == "." && Known.TryGetValue(k.Source + "." + t[i + 2].Source, out type))
                    next = i + 3;
                else if (k.Source == "Random" && i + 4 < to && t[i + 2].Source == "Range")
                    return Evaluate(i + 4, End(i + 4));
                else if (i + 1 < to && t[i + 1].Source == "(")
                {
                    guesses.TryGetValue("()" + k.Source, out type);
                    next = to;
                }
                else
                {
                    if (!guesses.TryGetValue(Key(i, k.Source), out type))
                        Members.TryGetValue(k.Source, out type);
                }

                // Follow .member, [index] and calls.
                while (next < to)
                {
                    if (t[next].Source == "." && next + 1 < to)
                    {
                        if (!Members.TryGetValue(t[next + 1].Source, out type)) type = null;
                        next += 2;
                    }
                    else if (t[next].Source == "[")
                    {
                        type = type != null && type.EndsWith("[]") ? type.Substring(0, type.Length - 2) : null;
                        next = End(next + 1) + 1;
                    }
                    else if (t[next].Source == "(") next = End(next + 1) + 1;
                    else return null;
                }
                return type;
            }

            private void AddAccessor(string name, string accessor, string type)
            {
                string[] entry;
                if (!properties.TryGetValue(name, out entry))
                    properties[name] = entry = new string[3];
                if (type != null && type != "void") entry[0] = type;
                entry[accessor == "get" ? 1 : 2] = "us_" + accessor + "_" + name;
            }

            // C# needs get and set in one property; each one calls the converted function.
            private string TakeProperties()
            {
                var sb = new StringBuilder();
                foreach (KeyValuePair<string, string[]> pair in properties)
                {
                    sb.Append("public ").Append(pair.Value[0] ?? "object").Append(' ').Append(pair.Key).Append(" { ");
                    if (pair.Value[1] != null) sb.Append("get { return ").Append(pair.Value[1]).Append("(); } ");
                    if (pair.Value[2] != null) sb.Append("set { ").Append(pair.Value[2]).Append("(value); } ");
                    sb.Append("}\n");
                }
                properties.Clear();
                return sb.ToString();
            }
        }
    }
}
