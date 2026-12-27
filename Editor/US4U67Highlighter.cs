using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace US4U67.Editor
{
    // Colors and word suggestions for US4U67 Studio.
    internal static class US4U67Highlighter
    {
        private const string Keywords = "var|function|if|else|for|in|while|do|switch|case|default|break|continue|return|" +
            "new|class|extends|implements|interface|enum|import|static|public|private|protected|yield|try|catch|finally|" +
            "throw|true|false|null|this|int|float|boolean|String|void";

        private const string Types = "Transform|GameObject|Vector2|Vector3|Quaternion|Input|Time|Debug|Mathf|Color|" +
            "Rigidbody|Collider|Renderer|AudioSource|Camera|Random|Physics|Array|Hashtable|WaitForSeconds|KeyCode";

        private static readonly Regex Tokens = new Regex(
            @"(?<comment>//[^\n]*|/\*[\s\S]*?(\*/|$))|(?<text>""(\\.|[^""\\\n])*""?|'(\\.|[^'\\\n])*'?)|" +
            @"\b(?<keyword>" + Keywords + @")\b|\b(?<type>" + Types + @")\b|\b(?<number>\d+(\.\d+)?f?)\b");

        private static readonly string[] Common = (Keywords + "|" + Types + "|" +
            "Start|Update|Awake|FixedUpdate|LateUpdate|OnEnable|OnDisable|OnCollisionEnter|OnTriggerEnter|" +
            "transform|gameObject|position|rotation|localScale|Translate|Rotate|GetComponent|Instantiate|Destroy|" +
            "GetAxis|GetKey|GetKeyDown|deltaTime|Log|StartCoroutine|velocity|AddForce|SetActive").Split('|');

        public static string Colorize(string code)
        {
            var result = new StringBuilder(code.Length * 2);
            int last = 0;
            foreach (Match m in Tokens.Matches(code))
            {
                result.Append(Escape(code.Substring(last, m.Index - last)));
                string color = m.Groups["comment"].Success ? "#6A9955"
                    : m.Groups["text"].Success ? "#CE9178"
                    : m.Groups["keyword"].Success ? "#569CD6"
                    : m.Groups["type"].Success ? "#4EC9B0" : "#B5CEA8";
                result.Append("<color=").Append(color).Append('>').Append(Escape(m.Value)).Append("</color>");
                last = m.Index + m.Length;
            }
            return result.Append(Escape(code.Substring(last))).ToString();
        }

        // Keeps code such as List.<int> from being read as a rich text tag.
        private static string Escape(string text)
        {
            return text.Replace("<", "<\u200B");
        }

        public static string WordBefore(string code, int cursor)
        {
            if (cursor < 0 || cursor > code.Length) return "";
            int start = cursor;
            while (start > 0 && (char.IsLetterOrDigit(code[start - 1]) || code[start - 1] == '_')) start--;
            return code.Substring(start, cursor - start);
        }

        public static List<string> Suggest(string code, string prefix)
        {
            var found = new List<string>();
            if (prefix.Length < 2 || char.IsDigit(prefix[0])) return found;

            var words = new List<string>(Common);
            foreach (Match m in Regex.Matches(code, @"\b[A-Za-z_]\w+\b"))
                words.Add(m.Value);

            foreach (string word in words)
            {
                if (word.Length > prefix.Length && word.StartsWith(prefix, System.StringComparison.OrdinalIgnoreCase) &&
                    !found.Contains(word))
                    found.Add(word);
                if (found.Count == 6) break;
            }
            return found;
        }
    }
}
