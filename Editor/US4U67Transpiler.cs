using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace US4U67.Editor
{
    // UnityScript (.js) -> C# transpiler.
    // Works on tokens and preserves line breaks, so that "#line" makes
    // CSxxxx errors point to the right line of the .js file.
    public static class US4U67Transpiler
    {
        public static bool ShouldTranspile(string usAssetPath)
        {
            string normalized = usAssetPath.Replace("\\", "/");
            if (!normalized.StartsWith("Assets/") || normalized.StartsWith("Assets/US4U67/"))
                return false;

            foreach (string part in normalized.Split('/'))
                if (part == "Editor" || part == "StreamingAssets" || part == "WebGLTemplates" || part == "node_modules")
                    return false;

            return true;
        }

        // Unity requires the file name to match the class name to recognize
        // the MonoScript, so source folders become subfolders.
        public static string GetGeneratedCsPath(string usAssetPath)
        {
            string normalized = usAssetPath.Replace("\\", "/");
            if (normalized.StartsWith("Assets/"))
                normalized = normalized.Substring("Assets/".Length);

            int slash = normalized.LastIndexOf('/');
            string folder = slash >= 0 ? normalized.Substring(0, slash + 1) : "";
            return "Assets/US4U67/Generated/" + folder + GetClassName(usAssetPath) + ".cs";
        }

        public static string GetClassName(string usAssetPath)
        {
            string raw = Path.GetFileNameWithoutExtension(usAssetPath);
            string clean = Regex.Replace(raw, @"[^a-zA-Z0-9_]", "_");
            if (string.IsNullOrEmpty(clean) || char.IsDigit(clean[0]) || Job.CsOnlyKeywords.Contains(clean))
                clean = "US_" + clean;
            return clean;
        }

        public static bool TryTranspileToCSharp(string usAssetPath, string sourceText, out string generatedCode)
        {
            return new Job(usAssetPath, sourceText ?? "").Run(out generatedCode);
        }

        private enum Kind { Id, Number, String, Punct, End }

        private sealed class Token
        {
            public Kind Kind;
            public string Source;   // original text (used for decisions)
            public string Out;      // emitted text
            public string Before = "";
            public string Trivia = ""; // whitespace and comments before the token
            public string After = "";
            public int Line, Column;
        }

        private sealed class Abort : Exception { }

        private sealed class Job
        {
            internal static readonly HashSet<string> CsOnlyKeywords = new HashSet<string>(
                ("abstract as base bool byte char checked const decimal delegate double event explicit extern " +
                 "fixed float goto implicit int lock long namespace object operator out params readonly ref sbyte " +
                 "sealed short sizeof stackalloc string struct uint ulong unchecked unsafe ushort volatile").Split(' '));

            private static readonly HashSet<string> Messages = new HashSet<string>(
                ("Awake Start Update FixedUpdate LateUpdate OnEnable OnDisable OnDestroy OnGUI OnValidate Reset " +
                 "OnCollisionEnter OnCollisionStay OnCollisionExit OnTriggerEnter OnTriggerStay OnTriggerExit " +
                 "OnCollisionEnter2D OnCollisionStay2D OnCollisionExit2D OnTriggerEnter2D OnTriggerStay2D OnTriggerExit2D " +
                 "OnMouseDown OnMouseUp OnMouseEnter OnMouseExit OnMouseOver OnMouseDrag OnBecameVisible " +
                 "OnBecameInvisible OnApplicationPause OnApplicationFocus OnApplicationQuit OnDrawGizmos " +
                 "OnDrawGizmosSelected OnAnimatorMove OnAnimatorIK OnControllerColliderHit").Split(' '));

            private static readonly HashSet<string> ComponentMembers = new HashSet<string>(
                "transform gameObject GetComponent StartCoroutine StopCoroutine Invoke InvokeRepeating".Split(' '));

            private readonly string path;
            private readonly string source;
            private readonly List<Token> t = new List<Token>();
            private int p;
            private int errors;
            private bool isBehaviour;
            private readonly HashSet<string> coroutines = new HashSet<string>();
            private readonly Dictionary<string, string> fields = new Dictionary<string, string>();
            private readonly Dictionary<string, string> locals = new Dictionary<string, string>();
            private readonly List<string> usings = new List<string> { "UnityEngine", "System.Collections", "System.Collections.Generic" };
            private readonly List<string> classAttributes = new List<string>();
            private bool inCoroutine;
            private string currentClass;    // nested class being parsed
            private string baseType;        // from "class FileName extends X"
            private readonly HashSet<string> declared = new HashSet<string>();

            // Shortcuts removed from Component/GameObject in modern Unity.
            private static readonly Dictionary<string, string> Shortcuts = new Dictionary<string, string>
            {
                { "rigidbody", "Rigidbody" }, { "rigidbody2D", "Rigidbody2D" }, { "collider", "Collider" },
                { "collider2D", "Collider2D" }, { "renderer", "Renderer" }, { "audio", "AudioSource" },
                { "camera", "Camera" }, { "light", "Light" }, { "animation", "Animation" },
                { "particleSystem", "ParticleSystem" }
            };

            public Job(string path, string source)
            {
                this.path = path.Replace("\\", "/");
                this.source = source.Replace("\r\n", "\n").Replace('\r', '\n').TrimStart('\uFEFF');
            }

            public bool Run(out string code)
            {
                string className = GetClassName(path);
                try
                {
                    CheckDuplicateName(className);
                    Lex();
                    CheckBrackets();
                    if (errors == 0)
                    {
                        Scan();
                        while (Cur.Kind != Kind.End)
                            TopLevel();
                    }
                }
                catch (Abort) { }
                catch (Exception e)
                {
                    Error(Cur, "US0999", "Internal transpiler failure: " + e.Message,
                        "Reduce the code near this line and report the case.");
                }

                if (errors > 0)
                {
                    code = "// US4U67: " + errors + " error(s) in " + path + ". See the Console (USxxxx).\n";
                    return false;
                }

                var sb = new StringBuilder("// AUTO-GENERATED BY US4U67. Do not edit directly.\n");
                foreach (string u in usings)
                    sb.Append("using ").Append(u).Append(";\n");
                sb.Append('\n');
                foreach (string a in classAttributes)
                    sb.Append(a).Append('\n');
                sb.Append("public class ").Append(className);
                if (baseType != null)
                    sb.Append(" : ").Append(baseType);
                else if (isBehaviour)
                    sb.Append(" : MonoBehaviour");
                sb.Append("\n{\n#line 1 \"");
                // #line paths are relative to the generated file's folder, so climb back to the project root.
                for (int up = GetGeneratedCsPath(path).Split('/').Length - 1; up > 0; up--)
                    sb.Append("../");
                sb.Append(path).Append("\"\n");
                sb.Append(Emit());
                sb.Append("\n#line default\n}\n");
                code = sb.ToString();
                return true;
            }

            // Two .js files with the same name would create duplicate classes (CS0101).
            private void CheckDuplicateName(string className)
            {
                if (!Directory.Exists("Assets")) return;

                foreach (string file in Directory.GetFiles("Assets", "*.js", SearchOption.AllDirectories))
                {
                    string other = file.Replace("\\", "/");
                    if (!string.Equals(other, path, StringComparison.OrdinalIgnoreCase) && other.EndsWith(".js", StringComparison.OrdinalIgnoreCase) && ShouldTranspile(other) &&
                        string.Equals(GetClassName(other), className, StringComparison.OrdinalIgnoreCase))
                    {
                        Error(new Token { Line = 1, Column = 1 }, "US0115",
                            "Another script uses the same class name: " + other, "Rename one of the .js files.");
                        return;
                    }
                }
            }

            // ---------------- diagnostics ----------------

            private void Error(Token at, string errorCode, string message, string help)
            {
                errors++;
                if (errors <= 30)
                    US4U67Diagnostics.LogError(path, at.Line, at.Column, errorCode, message, help);
            }

            private void Warn(Token at, string errorCode, string message, string help)
            {
                US4U67Diagnostics.LogWarning(path, at.Line, at.Column, errorCode, message, help);
            }

            // ---------------- lexer ----------------

            private void Lex()
            {
                string[] puncts =
                {
                    "===", "!==", "<<=", "==", "!=", "<=", "&&", "||", "++", "--", "+=", "-=", "*=", "/=",
                    "%=", "&=", "|=", "^=", "<<", "=>"
                };
                var trivia = new StringBuilder();
                int i = 0, line = 1, lineStart = 0, n = source.Length;

                while (i < n)
                {
                    char c = source[i];
                    char next = i + 1 < n ? source[i + 1] : '\0';

                    if (c == '\n') { trivia.Append(c); i++; line++; lineStart = i; continue; }
                    if (char.IsWhiteSpace(c)) { trivia.Append(c); i++; continue; }

                    bool pragma = c == '#' && source.Substring(lineStart, i - lineStart).Trim().Length == 0;
                    if (pragma || (c == '/' && next == '/'))
                    {
                        int end = source.IndexOf('\n', i);
                        if (end < 0) end = n;
                        if (!pragma) trivia.Append(source, i, end - i);
                        i = end;
                        continue;
                    }

                    var token = new Token { Line = line, Column = i - lineStart + 1 };
                    if (c == '/' && next == '*')
                    {
                        int end = source.IndexOf("*/", i + 2, StringComparison.Ordinal);
                        if (end < 0)
                        {
                            Error(token, "US0001", "Unterminated /* comment.", "Close it with */.");
                            throw new Abort();
                        }
                        for (; i < end + 2; i++)
                        {
                            trivia.Append(source[i]);
                            if (source[i] == '\n') { line++; lineStart = i + 1; }
                        }
                        continue;
                    }

                    int start = i;
                    if (char.IsLetter(c) || c == '_')
                    {
                        while (i < n && (char.IsLetterOrDigit(source[i]) || source[i] == '_')) i++;
                        token.Kind = Kind.Id;
                    }
                    else if (char.IsDigit(c) || (c == '.' && char.IsDigit(next)))
                    {
                        var m = new Regex(@"\G(0[xX][0-9a-fA-F]+[lL]?|(\d+(\.\d+)?|\.\d+)([eE][+-]?\d+)?[fFdDmMlL]?)").Match(source, i);
                        i += m.Length;
                        token.Kind = Kind.Number;
                    }
                    else if (c == '"' || c == '\'')
                    {
                        i++;
                        while (i < n && source[i] != c && source[i] != '\n')
                            i += source[i] == '\\' && i + 1 < n ? 2 : 1;
                        if (i >= n || source[i] != c)
                        {
                            Error(token, "US0002", "Unterminated string.", "Close the quotes on the same line.");
                            throw new Abort();
                        }
                        i++;
                        token.Kind = Kind.String;
                    }
                    else
                    {
                        token.Kind = Kind.Punct;
                        i++;
                        foreach (string op in puncts)
                        {
                            if (string.CompareOrdinal(source, start, op, 0, op.Length) == 0)
                            {
                                i = start + op.Length;
                                break;
                            }
                        }
                    }

                    token.Source = token.Out = source.Substring(start, i - start);
                    if (token.Kind == Kind.String && c == '\'')
                    {
                        string inner = token.Source.Substring(1, token.Source.Length - 2);
                        inner = Regex.Replace(inner, @"\\.|""", m => m.Value == "\"" ? "\\\"" : m.Value == "\\'" ? "'" : m.Value);
                        token.Out = "\"" + inner + "\"";
                    }
                    token.Trivia = trivia.ToString();
                    trivia.Length = 0;
                    t.Add(token);
                }

                t.Add(new Token { Kind = Kind.End, Source = "", Out = "", Trivia = trivia.ToString(), Line = line, Column = i - lineStart + 1 });
            }

            private void CheckBrackets()
            {
                var stack = new Stack<Token>();
                foreach (Token k in t)
                {
                    if (k.Source == "{" || k.Source == "(" || k.Source == "[")
                        stack.Push(k);
                    else if (k.Source == "}" || k.Source == ")" || k.Source == "]")
                    {
                        string open = k.Source == "}" ? "{" : k.Source == ")" ? "(" : "[";
                        if (stack.Count == 0 || stack.Peek().Source != open)
                        {
                            Error(k, "US0003", "'" + k.Source + "' has no matching pair.",
                                stack.Count == 0 ? "Remove the extra closing symbol." :
                                "Check the '" + stack.Peek().Source + "' opened on line " + stack.Peek().Line + ".");
                            return;
                        }
                        stack.Pop();
                    }
                }
                if (stack.Count > 0)
                    Error(stack.Peek(), "US0004", "'" + stack.Peek().Source + "' was never closed.", "Add the closing symbol.");
            }

            // First pass: find coroutines and whether the class is a component.
            private void Scan()
            {
                for (int i = 0; i < t.Count - 1; i++)
                {
                    if (ComponentMembers.Contains(t[i].Source) && (i == 0 || t[i - 1].Source != "."))
                        isBehaviour = true;
                    if ((t[i].Source == "var" || t[i].Source == "function") && t[i + 1].Kind == Kind.Id)
                        declared.Add(t[i + 1].Source);
                    if (t[i + 1].Source == ":")
                        declared.Add(t[i].Source);
                    if (Shortcuts.ContainsKey(t[i].Source) && (i == 0 || (t[i - 1].Source != "." && t[i - 1].Source != "var")) &&
                        t[i + 1].Source == ".")
                        isBehaviour = true;
                    if (t[i].Source != "function" || t[i + 1].Kind != Kind.Id)
                        continue;

                    string name = t[i + 1].Source;
                    if (Messages.Contains(name))
                        isBehaviour = true;

                    int j = i + 2, depth = 0;
                    while (j < t.Count - 1 && t[j].Source != "{") j++;
                    for (; j < t.Count - 1; j++)
                    {
                        if (t[j].Source == "{") depth++;
                        else if (t[j].Source == "}" && --depth == 0) break;
                        else if (t[j].Source == "yield")
                        {
                            coroutines.Add(name);
                            isBehaviour = true;
                        }
                    }
                }
            }

            // ---------------- parser helpers ----------------

            private Token Cur { get { return t.Count == 0 ? new Token { Line = 1, Column = 1, Source = "", Kind = Kind.End } : t[Math.Min(p, t.Count - 1)]; } }
            private Token Peek(int offset) { return t[Math.Min(p + offset, t.Count - 1)]; }
            private Token Prev { get { return t[Math.Max(p - 1, 0)]; } }
            private bool Is(string s) { return Cur.Source == s; }
            private Token Next() { Token k = Cur; if (p < t.Count - 1) p++; return k; }

            private bool Accept(string s)
            {
                if (!Is(s)) return false;
                Next();
                return true;
            }

            private Token Expect(string s, string help)
            {
                if (Is(s)) return Next();
                Error(Cur, "US0101", "Expected '" + s + "', found '" + (Cur.Kind == Kind.End ? "end of file" : Cur.Source) + "'.", help);
                throw new Abort();
            }

            private void Fail(string errorCode, string message, string help)
            {
                Error(Cur, errorCode, message, help);
                Recover();
            }

            // Skip the broken statement so the rest can still be diagnosed.
            private void Recover()
            {
                int depth = 0;
                while (Cur.Kind != Kind.End)
                {
                    if (depth == 0 && Is("}")) return;
                    Token k = Next();
                    if (k.Source == "{" || k.Source == "(" || k.Source == "[") depth++;
                    else if (k.Source == ")" || k.Source == "]") depth--;
                    else if (k.Source == "}") { if (--depth <= 0) return; }
                    else if (k.Source == ";" && depth <= 0) return;
                }
            }

            private static bool Continues(Token before, Token after)
            {
                const string binary = " = + - * / % == != === !== < > <= >= && || & | ^ << += -= *= /= %= &= |= ^= <<= ? : , . ! ~ new ";
                if (binary.Contains(" " + before.Source + " ")) return true;
                return after.Source != "!" && after.Source != "~" && after.Source != "new" && binary.Contains(" " + after.Source + " ");
            }

            // Consume an expression. Ends at ';', at a 'stops' separator or at end of line.
            private void Expression(string stops, bool lineEnds)
            {
                int depth = 0, start = p;
                while (Cur.Kind != Kind.End)
                {
                    if (depth == 0)
                    {
                        if (Is(";") || Is(")") || Is("]") || Is("}") || (Cur.Source.Length > 0 && stops.Contains(" " + Cur.Source + " "))) return;
                        if (lineEnds && p > start && Cur.Trivia.Contains("\n") && !Continues(Prev, Cur)) return;
                    }
                    if (Is("(") || Is("[") || Is("{")) depth++;
                    else if (Is(")") || Is("]") || Is("}")) depth--;
                    Rewrite();
                }
            }

            private void EndStatement()
            {
                if (Accept(";")) return;
                if (Is("}") || Cur.Kind == Kind.End || Cur.Trivia.Contains("\n")) { Prev.After += ";"; return; }
                Error(Cur, "US0103", "Expected end of statement before '" + Cur.Source + "'.", "Add ';'.");
                Recover();
            }

            private string TypeOf(string name)
            {
                string type;
                if (locals.TryGetValue(name, out type) || fields.TryGetValue(name, out type)) return type;
                return null;
            }

            // Rewrite the current token (inside expressions) and advance.
            private void Rewrite()
            {
                Token k = Cur;
                Token next = Peek(1);
                bool member = p > 0 && Prev.Source == ".";

                if (k.Kind == Kind.Number) Suffix(k);
                else if (k.Source == "===" || k.Source == "!==") k.Out = k.Source.Substring(0, 2);
                else if (k.Source == "." && next.Source == "<") k.Out = ""; // List.<T>
                else if (k.Source == "function")
                {
                    Error(k, "US0301", "Anonymous or nested functions are not supported.", "Declare a named function at class level.");
                }
                else if (k.Kind == Kind.Id && !Legacy(k, next, member))
                {
                    switch (k.Source)
                    {
                        case "boolean": k.Out = "bool"; break;
                        case "String": k.Out = "string"; break;
                        case "instanceof": k.Out = "is"; break;
                        case "super": k.Out = "base"; break;
                        case "eval":
                            Error(k, "US0302", "eval() does not exist in C#.", "Replace it with explicit logic.");
                            break;
                        case "Array":
                        case "Function":
                            if (!member)
                                Error(k, "US0303", "The UnityScript type '" + k.Source + "' is not supported.",
                                    "Use T[] or List.<T>; for callbacks use System.Action or System.Func.");
                            break;
                        case "Vector2":
                        case "Vector3":
                        case "Vector4":
                        case "Color":
                        case "Rect":
                        case "WaitForSeconds":
                        case "WaitForSecondsRealtime":
                        case "WaitForEndOfFrame":
                        case "WaitForFixedUpdate":
                            // UnityScript allowed calling constructors without 'new'.
                            if (!member && next.Source == "(" && (p == 0 || (Prev.Source != "new" && Prev.Source != "function")))
                                k.Before = "new ";
                            break;
                        case "parseInt":
                        case "parseFloat":
                            if (!member) k.Out = k.Source == "parseInt" ? "int.Parse" : "float.Parse";
                            break;
                        case "print":
                            if (!member && !isBehaviour) k.Out = "Debug.Log";
                            break;
                        case "length":
                            if (member && p > 1)
                            {
                                string owner = TypeOf(t[p - 2].Source);
                                if (owner != null && (owner == "string" || owner.EndsWith("]"))) k.Out = "Length";
                            }
                            break;
                        case "GetComponent":
                        case "GetComponentInChildren":
                        case "GetComponentInParent":
                        case "AddComponent":
                            Token arg = Peek(2);
                            if (next.Source == "(" && Peek(3).Source == ")" && arg.Kind == Kind.Id &&
                                char.IsUpper(arg.Source[0]) && TypeOf(arg.Source) == null)
                            {
                                k.After = "<" + arg.Source + ">";
                                arg.Out = "";
                            }
                            break;
                        default:
                            if (CsOnlyKeywords.Contains(k.Source) && TypeOf(k.Source) != null) k.Out = "@" + k.Source;
                            break;
                    }

                    if (!member && coroutines.Contains(k.Source) && next.Source == "(" && p > 0 &&
                        (Prev.Source == ";" || Prev.Source == "{" || Prev.Source == "}" || Prev.Source == ")" ||
                         Prev.Source == "yield" || k.Trivia.Contains("\n")) &&
                        !(p > 1 && Prev.Source == "(" ))
                    {
                        int depth = 0;
                        for (int j = p + 1; j < t.Count; j++)
                        {
                            if (t[j].Source == "(") depth++;
                            else if (t[j].Source == ")" && --depth == 0) { t[j].After += ")"; k.Before += "StartCoroutine("; break; }
                        }
                    }
                }
                Next();
            }

            // Rewrites APIs that old projects use and modern Unity removed or renamed.
            private bool Legacy(Token k, Token next, bool member)
            {
                const string scenes = "UnityEngine.SceneManagement.SceneManager";
                string name = k.Source;
                string component;

                if (name == "Application" && !member && next.Source == ".")
                {
                    Token api = Peek(2);
                    switch (api.Source)
                    {
                        case "LoadLevel": api.Out = "LoadScene"; break;
                        case "LoadLevelAsync": api.Out = "LoadSceneAsync"; break;
                        case "loadedLevelName": api.Out = "GetActiveScene().name"; break;
                        case "loadedLevel": api.Out = "GetActiveScene().buildIndex"; break;
                        case "LoadLevelAdditive":
                            api.Out = "LoadScene";
                            int close = Closing(p + 3);
                            if (close > 0) t[close].Before = ", UnityEngine.SceneManagement.LoadSceneMode.Additive";
                            break;
                        default: return false;
                    }
                    k.Out = scenes;
                    return false;
                }

                Token owner = member && p > 1 ? t[p - 2] : null;
                string ownerType = owner == null ? null : TypeOf(owner.Source);
                bool onObject = owner != null && (owner.Source == "gameObject" || owner.Source == "transform" ||
                                                  ownerType == "GameObject" || ownerType == "Transform");

                if (Shortcuts.TryGetValue(name, out component) && next.Source != ":" &&
                    (onObject || (!member && !declared.Contains(name))))
                {
                    k.Out = "GetComponent<" + component + ">()";
                    return true;
                }

                if (name == "velocity" && owner != null &&
                    (owner.Source.StartsWith("rigidbody") && !declared.Contains(owner.Source) ||
                     ownerType == "Rigidbody" || ownerType == "Rigidbody2D"))
                {
                    k.Out = "linearVelocity";
                    return true;
                }

                if (onObject && name == "SetActiveRecursively")
                {
                    k.Out = "SetActive";
                    return true;
                }

                if (onObject && name == "active")
                {
                    if (next.Source != "=")
                    {
                        k.Out = "activeSelf";
                        return true;
                    }
                    int end = p + 2, depth = 0;
                    while (t[end].Kind != Kind.End)
                    {
                        string x = t[end].Source;
                        if (depth == 0 && (x == ";" || x == "}" || x == ")" || (end > p + 2 && t[end].Trivia.Contains("\n")))) break;
                        if (x == "(" || x == "[") depth++;
                        else if (x == ")" || x == "]") depth--;
                        end++;
                    }
                    k.Out = "SetActive(";
                    next.Out = "";
                    next.Trivia = "";
                    t[p + 2].Trivia = "";
                    t[end - 1].After += ")";
                    return true;
                }

                if (!member && !declared.Contains(name) && (name == "guiText" || name == "guiTexture"))
                    Error(k, "US0307", "'" + name + "' was removed from Unity.", "Rebuild this UI with Canvas and UI components.");

                return false;
            }

            private int Closing(int open)
            {
                if (t[Math.Min(open, t.Count - 1)].Source != "(") return -1;
                int depth = 0;
                for (int j = open; j < t.Count; j++)
                {
                    if (t[j].Source == "(") depth++;
                    else if (t[j].Source == ")" && --depth == 0) return j;
                }
                return -1;
            }

            private static void Suffix(Token k)
            {
                string s = k.Source;
                if (s.StartsWith("0x") || s.StartsWith("0X")) return;
                if (s.IndexOfAny(new[] { '.', 'e', 'E' }) >= 0 && "fFdDmM".IndexOf(s[s.Length - 1]) < 0)
                    k.Out = s + "f";
            }

            // Read a UnityScript type and return the C# equivalent.
            private string ReadType()
            {
                if (Cur.Kind != Kind.Id)
                {
                    Error(Cur, "US0104", "Type name expected.", "Example: var health : int = 10;");
                    throw new Abort();
                }
                Token first = Cur;
                var sb = new StringBuilder();
                Rewrite();
                sb.Append(first.Out);
                while (Is("."))
                {
                    Next();
                    if (Is("<")) break;
                    sb.Append('.').Append(Next().Source);
                }
                if (Accept("<"))
                {
                    var args = new List<string>();
                    do args.Add(ReadType()); while (Accept(","));
                    Expect(">", "Close the generic type with '>'.");
                    sb.Append('<').Append(string.Join(", ", args.ToArray())).Append('>');
                }
                while (Accept("["))
                {
                    sb.Append('[');
                    while (Accept(",")) sb.Append(',');
                    Expect("]", "Use the type[] format.");
                    sb.Append(']');
                }
                return sb.ToString();
            }

            private void Erase(int from, int to)
            {
                for (int i = from; i < to; i++)
                {
                    t[i].Out = ""; t[i].Before = ""; t[i].After = "";
                    if (t[i].Trivia.Trim().Length == 0 && !t[i].Trivia.Contains("\n")) t[i].Trivia = "";
                }
            }

            // ---------------- declarations ----------------

            private void TopLevel()
            {
                if (Accept(";")) return;

                if (Is("import"))
                {
                    int start = p;
                    Next();
                    var name = new StringBuilder();
                    do name.Append(Next().Source); while (Is(".") || Prev.Source == ".");
                    Accept(";");
                    if (!usings.Contains(name.ToString())) usings.Add(name.ToString());
                    Erase(start, p);
                    return;
                }

                if (Is("@")) { Attribute(); return; }

                int modifiersStart = p;
                while (Is("public") || Is("private") || Is("protected") || Is("internal") || Is("static") || Is("virtual") || Is("override"))
                    Next();

                if (Is("var")) { Variables(modifiersStart, true); EndStatement(); }
                else if (Is("function")) Function(modifiersStart);
                else if (Is("enum"))
                {
                    if (p == modifiersStart) Cur.Before = "public ";
                    while (!Is("{") && Cur.Kind != Kind.End) Next();
                    int depth = 0;
                    do
                    {
                        if (Is("{")) depth++;
                        else if (Is("}")) depth--;
                        Rewrite();
                    } while (depth > 0 && Cur.Kind != Kind.End);
                }
                else if (Is("class")) Class(modifiersStart);
                else if (Is("interface"))
                    Fail("US0304", "Declaring 'interface' inside a .js file is not supported yet.",
                        "Move the interface to a separate .cs file.");
                else if (Is("}")) { Error(Cur, "US0003", "'}' has no matching pair.", "Remove the extra closing symbol."); Next(); }
                else
                    Fail("US0105", "Statement outside of a function.", "Move the code into Start() or another function.");
            }

            // "class Item { ... }" becomes a serializable nested class. A class with the same
            // name as the file is the script itself, so its wrapper is removed.
            private void Class(int modifiersStart)
            {
                if (currentClass != null)
                {
                    Fail("US0304", "A class inside another class is not supported.", "Declare it at the top level.");
                    return;
                }
                Token keyword = Next();
                Token name = Next();
                bool isScript = name.Source == GetClassName(path);
                Token extends = null;
                string parent = null;
                if (Is("extends"))
                {
                    extends = Next();
                    parent = ReadType();
                }
                Token open = Expect("{", "Open the class with '{'.");

                if (isScript)
                {
                    baseType = parent;
                    Erase(modifiersStart, p);
                }
                else
                {
                    Erase(modifiersStart, t.IndexOf(keyword));
                    keyword.Before = "[System.Serializable] public ";
                    if (extends != null) extends.Out = ":";
                    currentClass = name.Source;
                }

                while (!Is("}") && Cur.Kind != Kind.End) TopLevel();
                Token close = Expect("}", "Close the class with '}'.");
                if (isScript) { close.Out = ""; open.Out = ""; }
                currentClass = null;
            }

            private void Attribute()
            {
                int start = p;
                Next();
                bool classLevel = Accept("script");
                var text = new StringBuilder(Next().Source);
                while (Accept(".")) text.Append('.').Append(Next().Source);

                if (Is("("))
                {
                    int depth = 0;
                    bool require = text.ToString() == "RequireComponent";
                    do
                    {
                        Token k = Cur;
                        if (k.Source == "(") depth++;
                        else if (k.Source == ")") depth--;
                        bool typeArg = require && k.Kind == Kind.Id && k.Source != "typeof" && t[p - 2].Source != "typeof" &&
                                       Prev.Source != "." && Peek(1).Source != "(" && Peek(1).Source != ".";
                        Rewrite();
                        text.Append(typeArg ? "typeof(" + k.Out + ")" : k.Out);
                        if (k.Source == ",") text.Append(' ');
                    } while (depth > 0 && Cur.Kind != Kind.End);
                }
                Accept(";");
                Erase(start, p);

                string name = text.ToString();
                if (classLevel || name.StartsWith("RequireComponent") || name.StartsWith("ExecuteInEditMode") ||
                    name.StartsWith("ExecuteAlways") || name.StartsWith("AddComponentMenu") || name.StartsWith("DisallowMultipleComponent"))
                    classAttributes.Add("[" + name + "]");
                else
                    t[start].Out = "[" + name + "]";
            }

            private void Variables(int modifiersStart, bool isField)
            {
                Token keyword = Next();
                var modifiers = new StringBuilder();
                for (int i = modifiersStart; i < p - 1; i++) modifiers.Append(t[i].Source).Append(' ');
                if (isField && (modifiersStart == p - 1 || modifiers.ToString() == "static "))
                    modifiers.Insert(0, "public ");
                Erase(modifiersStart, p - 1);
                string prefix = modifiers.ToString();

                while (true)
                {
                    if (Cur.Kind != Kind.Id)
                    {
                        Fail("US0106", "Variable name expected after 'var'.", "Example: var health : int = 10;");
                        return;
                    }
                    Token name = Next();
                    if (CsOnlyKeywords.Contains(name.Source)) name.Out = "@" + name.Source;

                    string type = null;
                    int typeStart = p;
                    if (Accept(":")) type = ReadType();
                    Erase(typeStart, p);
                    int afterType = p;

                    if (!isField && Is("in")) // for (var x in list)
                    {
                        keyword.Out = type ?? (Peek(1).Source == "transform" ? "Transform" : "var");
                        (isField ? fields : locals)[name.Source] = type ?? "var";
                        return;
                    }

                    string inferred = null;
                    if (Accept("="))
                    {
                        Token value = Cur.Source == "-" ? Peek(1) : Cur;
                        if (value.Kind == Kind.Number)
                            inferred = value.Source.StartsWith("0x") || value.Source.IndexOfAny(new[] { '.', 'e', 'E', 'f', 'F' }) < 0 ? "int" : "float";
                        else if (value.Kind == Kind.String) inferred = "string";
                        else if (value.Source == "true" || value.Source == "false") inferred = "bool";
                        else if (value.Source == "new") inferred = "new";

                        if (Is("["))
                        {
                            if (type == null || !type.EndsWith("[]"))
                                Error(Cur, "US0107", "Array literal [..] needs a declared type.", "Example: var v : int[] = [1, 2];");
                            else
                            {
                                Cur.Out = "new " + type + " {";
                                int depth = 0;
                                do
                                {
                                    if (Is("[")) depth++;
                                    else if (Is("]") && --depth == 0) { Cur.Out = "}"; Next(); break; }
                                    Rewrite();
                                } while (Cur.Kind != Kind.End);
                            }
                        }

                        int valueStart = p;
                        Expression(" , ", true);
                        if (type == "double" || type == "decimal")
                            for (int i = valueStart; i < p; i++)
                                if (t[i].Kind == Kind.Number) t[i].Out = t[i].Source + (type == "decimal" ? "m" : "");

                        if (inferred == "new" && type == null && isField)
                        {
                            int i = valueStart + 1;
                            var made = new StringBuilder();
                            while (i < p && t[i].Source != "(" && t[i].Source != "[") made.Append(t[i++].Out);
                            inferred = i < p && t[i].Source == "(" ? made.ToString() : null;
                        }
                        if (!isField && value.Source == "null" && type == null)
                            Error(value, "US0108", "Cannot infer a type from 'null'.", "Declare the type: var x : GameObject = null;");
                    }
                    else if (type == null)
                        Error(name, "US0109", "'" + name.Source + "' has neither a type nor a value.", "Declare: var " + name.Source + " : float;");
                    else if (!isField)
                        t[afterType - 1 >= typeStart ? typeStart - 1 : afterType - 1].After += " = default(" + type + ")";

                    if (type == null && isField)
                    {
                        type = inferred == "new" ? null : inferred;
                        if (type == null)
                            Error(name, "US0110", "Field '" + name.Source + "' needs an explicit type.",
                                "C# fields cannot use 'var'. Use: var " + name.Source + " : Type = ...;");
                    }

                    (isField ? fields : locals)[name.Source] = type ?? inferred ?? "var";
                    string declared = prefix + (type ?? "var") + " ";
                    keyword.Out = "";
                    name.Before = declared;
                    if (keyword.Trivia.Length > 0 && name.Trivia == " ") name.Trivia = "";

                    if (!Is(",")) break;
                    Cur.Out = ";";
                    Next();
                }
            }

            private void Function(int modifiersStart)
            {
                Token keyword = Next();
                if (Cur.Kind != Kind.Id || Peek(1).Source != "(")
                {
                    Error(Cur, "US0102", "Malformed function declaration.", "Use: function Name(a : float) : void { ... }");
                    Recover();
                    return;
                }
                Token name = Next();
                Next();
                locals.Clear();

                while (!Is(")"))
                {
                    Token parameter = Next();
                    int typeStart = p;
                    if (!Accept(":"))
                    {
                        Error(parameter, "US0111", "Parameter '" + parameter.Source + "' has no type.", "Use: " + parameter.Source + " : float");
                        throw new Abort();
                    }
                    string type = ReadType();
                    Erase(typeStart, p);
                    if (CsOnlyKeywords.Contains(parameter.Source)) parameter.Out = "@" + parameter.Source;
                    parameter.Before = type + " ";
                    locals[parameter.Source] = type;
                    if (!Accept(",")) break;
                }
                Expect(")", "Close the parameter list.");

                string returnType = null;
                int returnStart = p;
                if (Accept(":")) returnType = ReadType();
                Erase(returnStart, p);

                if (coroutines.Contains(name.Source)) returnType = "IEnumerator";
                else if (returnType == null)
                {
                    int depth = 0;
                    for (int j = p; j < t.Count - 1; j++)
                    {
                        if (t[j].Source == "{") depth++;
                        else if (t[j].Source == "}" && --depth == 0) break;
                        else if (t[j].Source == "return" && !t[j + 1].Trivia.Contains("\n") && t[j + 1].Source != ";" && t[j + 1].Source != "}")
                        {
                            Error(name, "US0112", "'" + name.Source + "' returns a value but declares no return type.",
                                "Use: function " + name.Source + "(...) : Type");
                            break;
                        }
                    }
                    returnType = "void";
                }

                var modifiers = new StringBuilder();
                for (int i = modifiersStart; t[i] != keyword; i++) modifiers.Append(t[i].Source).Append(' ');
                if (modifiersStart == t.IndexOf(keyword) && !Messages.Contains(name.Source)) modifiers.Append("public ");
                else if (modifiers.ToString() == "static ") modifiers.Insert(0, "public ");
                Erase(modifiersStart, t.IndexOf(keyword));
                bool constructor = currentClass != null && name.Source == currentClass;
                keyword.Out = constructor ? modifiers.ToString().TrimEnd() : modifiers + returnType;

                if (!Is("{"))
                {
                    Error(Cur, "US0102", "Expected '{' after the signature of '" + name.Source + "'.", "Open the function body.");
                    Recover();
                    return;
                }
                inCoroutine = coroutines.Contains(name.Source);
                Block();
                inCoroutine = false;
                locals.Clear();
            }

            // ---------------- statements ----------------

            private void Block()
            {
                Expect("{", "Open the block with '{'.");
                while (!Is("}") && Cur.Kind != Kind.End) Statement();
                Expect("}", "Close the block with '}'.");
            }

            private void Condition()
            {
                Expect("(", "The condition needs parentheses.");
                string type = TypeOf(Cur.Source);
                if (Peek(1).Source == ")" && (type == "int" || type == "float" || type == "string"))
                    Error(Cur, "US0113", "A condition of type " + type + " is not a bool in C#.", "Compare explicitly, e.g. (x != 0).");
                Expression("", false);
                Expect(")", "Close the condition with ')'.");
            }

            // Returns true when the statement ends the flow (used by switch).
            private bool Statement()
            {
                switch (Cur.Source)
                {
                    case "{":
                    {
                        Next();
                        bool jumps = false;
                        while (!Is("}") && Cur.Kind != Kind.End) jumps = Statement();
                        Expect("}", "Close the block.");
                        return jumps;
                    }
                    case ";": Next(); return false;
                    case "var": Variables(p, false); EndStatement(); return false;
                    case "if":
                    {
                        Next(); Condition();
                        bool first = Statement();
                        if (!Accept("else")) return false;
                        bool second = Statement();
                        return first && second;
                    }
                    case "while": Next(); Condition(); Statement(); return false;
                    case "do":
                        Next(); Statement();
                        Expect("while", "Use do { } while (cond);");
                        Condition(); EndStatement(); return false;
                    case "for": For(); return false;
                    case "switch": Switch(); return false;
                    case "try":
                        Next(); Block();
                        while (Accept("catch")) Catch();
                        if (Accept("finally")) Block();
                        return false;
                    case "return":
                    case "break":
                    case "continue":
                    case "throw":
                    {
                        Token k = Next();
                        if (k.Source == "return" && inCoroutine && (Is(";") || Is("}") || Cur.Trivia.Contains("\n"))) k.Out = "yield break";
                        if (!Cur.Trivia.Contains("\n")) Expression("", true);
                        EndStatement();
                        return true;
                    }
                    case "yield":
                    {
                        Token k = Next();
                        if (Is(";") || Is("}") || Cur.Trivia.Contains("\n")) k.Out = "yield return null";
                        else if (!Is("return") && !Is("break")) { k.Out = "yield return"; Expression("", true); }
                        else { Next(); Expression("", true); }
                        EndStatement();
                        return false;
                    }
                    case "function":
                        Fail("US0301", "A function inside a function is not supported.", "Move it to class level.");
                        return false;
                    case "else":
                    case "case":
                    case "default":
                    case "catch":
                        Fail("US0114", "'" + Cur.Source + "' was not expected.", "Check the braces of the previous block.");
                        return false;
                    default:
                        if (!StructAssignment())
                        {
                            Expression("", true);
                            EndStatement();
                        }
                        return false;
                }
            }

            // transform.position.x = v;  ->  { var u = transform.position; u.x = v; transform.position = u; }
            private bool StructAssignment()
            {
                int i = p;
                while (t[i].Kind == Kind.Id && t[i + 1].Source == ".") i += 2;
                if (t[i].Kind != Kind.Id || i - p < 4) return false;

                string axis = t[i].Source, property = t[i - 2].Source, op = t[i + 1].Source;
                if (!Regex.IsMatch(axis, "^[xyzrgba]$") ||
                    !Regex.IsMatch(property, "^(position|localPosition|eulerAngles|localEulerAngles|localScale|velocity|linearVelocity|angularVelocity|color)$") ||
                    !Regex.IsMatch(op, @"^(=|\+=|-=|\*=|/=)$"))
                    return false;

                string temp = "_us" + t[p].Line + "_" + t[p].Column;
                int first = p;
                while (p < i - 1) Rewrite();

                var owner = new StringBuilder();
                for (int j = first; j < p; j++) owner.Append(t[j].Before).Append(t[j].Out).Append(t[j].After);

                for (int j = first; j < p; j++) { t[j].Out = ""; t[j].Before = ""; t[j].After = ""; }
                t[first].Before = "{ var " + temp + " = " + owner + "; " + temp;
                p = i + 2;
                Expression("", true);
                EndStatement();
                t[p - 1].After += " " + owner + " = " + temp + "; }";
                return true;
            }

            private void For()
            {
                Next();
                Expect("(", "Use for (...).");
                if (Is("var"))
                {
                    Variables(p, false);
                }
                else Expression(" in ", false);

                if (Accept("in"))
                {
                    for (int i = p - 2; i >= 0; i--)
                        if (t[i].Source == "for") { t[i].Out = "foreach"; break; }
                    Expression("", false);
                }
                else
                {
                    Expect(";", "Use for (init; cond; step).");
                    Expression("", false);
                    Expect(";", "Use for (init; cond; step).");
                    Expression("", false);
                }
                Expect(")", "Close the for with ')'.");
                Statement();
            }

            private void Catch()
            {
                if (!Accept("("))
                {
                    Block();
                    return;
                }
                Token name = Next();
                int typeStart = p;
                string type = Accept(":") ? ReadType() : "System.Exception";
                Erase(typeStart, p);
                name.Before = type + " ";
                Expect(")", "Close the catch.");
                Block();
            }

            private void Switch()
            {
                Next();
                Expect("(", "Use switch (value).");
                Expression("", false);
                Expect(")", "Close the switch with ')'.");
                Expect("{", "Open the switch with '{'.");

                Token last = null;      // last token of the previous section
                bool jumps = true, hasCode = false;

                while (Is("case") || Is("default"))
                {
                    bool isDefault = Next().Source == "default";
                    int labelStart = p;
                    if (!isDefault) Expression(" : ", false);
                    var label = new StringBuilder(isDefault ? " goto default;" : " goto case ");
                    if (!isDefault)
                    {
                        for (int i = labelStart; i < p; i++) label.Append(t[i].Out);
                        label.Append(';');
                    }
                    Expect(":", "Use case value:");

                    if (hasCode && !jumps) last.After += label.ToString();
                    hasCode = false;
                    jumps = false;

                    while (!Is("case") && !Is("default") && !Is("}") && Cur.Kind != Kind.End)
                    {
                        jumps = Statement();
                        hasCode = true;
                        last = Prev;
                    }
                }

                if (last != null || Prev.Source == ":")
                    if (!jumps) Prev.After += " break;";
                Expect("}", "Close the switch with '}'.");
            }

            // ---------------- output ----------------

            private string Emit()
            {
                var sb = new StringBuilder();
                foreach (Token k in t)
                {
                    sb.Append(k.Trivia).Append(k.Before).Append(k.Out).Append(k.After);
                }
                return Reindent(sb.ToString());
            }

            private static string Reindent(string code)
            {
                var result = new StringBuilder();
                int depth = 0;
                bool inComment = false;
                string[] lines = code.TrimEnd().Split('\n');

                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i].Trim();
                    string bare = Regex.Replace(line, "\"(\\\\.|[^\"\\\\])*\"", "\"\"");
                    if (inComment)
                    {
                        int end = bare.IndexOf("*/", StringComparison.Ordinal);
                        if (end >= 0) { inComment = false; bare = bare.Substring(end + 2); }
                        else bare = "";
                    }
                    bare = Regex.Replace(bare, @"/\*.*?\*/|//.*", "");
                    int open = bare.IndexOf("/*", StringComparison.Ordinal);
                    if (open >= 0) { inComment = true; bare = bare.Substring(0, open); }

                    int level = depth - (line.StartsWith("}") ? 1 : 0);
                    if (line.Length > 0)
                        result.Append(' ', 4 * (1 + Math.Max(0, level))).Append(line);
                    if (i < lines.Length - 1) result.Append('\n');

                    foreach (char c in bare)
                    {
                        if (c == '{') depth++;
                        else if (c == '}') depth--;
                    }
                }
                return result.ToString();
            }
        }
    }
}
