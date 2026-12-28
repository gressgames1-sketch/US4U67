using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.ShortcutManagement;
using UnityEngine;
using Unity.Scripting.LifecycleManagement;

namespace US4U67.Editor
{
    [NoAutoStaticsCleanup]
    public class US4U67StudioWindow : EditorWindow
    {
        [SerializeField] private string _activeUsPath;
        [SerializeField] private string _editorBuffer = "";
        [SerializeField] private string _savedSnapshot = "";
        private string _generatedPreview = "";
        private string _statusMessage = "Ready";
        private MessageType _statusType = MessageType.Info;

        private string _searchFilter = "";
        private Vector2 _sidebarScroll;
        private Vector2 _codeScroll;
        private Vector2 _bottomScroll;
        private int _bottomTab; // 0 = Diagnostics, 1 = Generated C#
        private readonly List<string> _usFiles = new List<string>();
        private readonly List<string> _diagnostics = new List<string>();

        // Palette inspired by classic MonoDevelop-Unity
        private static readonly Color BgWindow = new Color(0.16f, 0.17f, 0.19f, 1f);
        private static readonly Color BgToolbar = new Color(0.13f, 0.14f, 0.16f, 1f);
        private static readonly Color BgSidebar = new Color(0.14f, 0.15f, 0.17f, 1f);
        private static readonly Color BgGutter = new Color(0.12f, 0.13f, 0.15f, 1f);
        private static readonly Color BgEditor = new Color(0.10f, 0.11f, 0.12f, 1f);
        private static readonly Color BgActiveItem = new Color(0.24f, 0.36f, 0.52f, 1f);
        private static readonly Color AccentGold = new Color(1.0f, 0.85f, 0.05f, 1f);
        private static readonly Color TextMuted = new Color(0.62f, 0.65f, 0.70f, 1f);

        private GUIStyle _codeStyle;
        private GUIStyle _inputStyle;
        private GUIStyle _colorStyle;
        private string _colorSource;
        private string _colorText = "";
        private int _cursor;
        [SerializeField] private List<string> _undo = new List<string>();
        [SerializeField] private List<string> _redo = new List<string>();
        private double _lastEdit;
        private int _selection;
        [SerializeField] private bool _useColors = true;
        private GUIStyle _gutterStyle;
        private GUIStyle _headerStyle;
        private GUIStyle _tabStyle;
        private GUIStyle _tabActiveStyle;

        [MenuItem("Window/US4U67/Script Studio")]
        public static void OpenWindow()
        {
            var win = GetWindow<US4U67StudioWindow>("US4U67 Studio");
            win.minSize = new Vector2(820, 500);
            win.Show();
        }

        public static void OpenScript(string usAssetPath)
        {
            var win = GetWindow<US4U67StudioWindow>("US4U67 Studio");
            win.minSize = new Vector2(820, 500);
            win.RefreshFileList();
            win.TryOpen(usAssetPath);
            win.Show();
            win.Focus();
        }

        private void OnEnable()
        {
            titleContent = new GUIContent("US4U67 Studio", US4U67AssetLifecycle.GetOrCreatePaperIcon(32));
            RefreshFileList();

            saveChangesMessage = "US4U67 Studio has unsaved changes. Save before closing?";

            // After a recompile, keep unsaved text.
            if (_editorBuffer != _savedSnapshot)
                return;

            if (!string.IsNullOrEmpty(_activeUsPath) && File.Exists(_activeUsPath))
                LoadScript(_activeUsPath);
            else if (_usFiles.Count > 0)
                LoadScript(_usFiles[0]);
        }

        // Ask what to do with unsaved text before switching files.
        private void TryOpen(string path)
        {
            if (path == _activeUsPath && _editorBuffer != _savedSnapshot)
                return;

            if (_editorBuffer != _savedSnapshot)
            {
                int choice = EditorUtility.DisplayDialogComplex(
                    "US4U67 Studio",
                    "Save changes to " + Path.GetFileName(_activeUsPath) + "?",
                    "Save", "Cancel", "Discard");
                if (choice == 1)
                    return;
                if (choice == 0)
                    SaveAndTranspile();
            }

            GUI.FocusControl(null);
            LoadScript(path);
            hasUnsavedChanges = false;
            Repaint();
        }

        public override void SaveChanges()
        {
            SaveAndTranspile();
            base.SaveChanges();
        }

        public override void DiscardChanges()
        {
            _editorBuffer = _savedSnapshot;
            base.DiscardChanges();
        }

        // Built-in editor icons. Falls back to plain text if an icon is missing.
        private static GUIContent Iconed(string iconName, string text)
        {
            Texture2D icon = null;
            if (EditorGUIUtility.isProSkin)
                icon = EditorGUIUtility.FindTexture("d_" + iconName);
            if (icon == null)
                icon = EditorGUIUtility.FindTexture(iconName);
            return new GUIContent(text, icon);
        }

        private static GUIContent DiagnosticContent(string message)
        {
            string icon = message.StartsWith("[ERROR]") ? "console.erroricon.sml"
                : message.StartsWith("[WARNING]") || message.StartsWith("[NOTE]") ? "console.warnicon.sml"
                : "console.infoicon.sml";
            return Iconed(icon, message);
        }

        private void EnsureStyles()
        {
            if (_codeStyle != null)
                return;

            _codeStyle = new GUIStyle(EditorStyles.textArea)
            {
                font = EditorStyles.standardFont,
                fontSize = 13,
                wordWrap = false,
                richText = false,
                padding = new RectOffset(8, 8, 6, 6)
            };
            _codeStyle.normal.textColor = new Color(0.92f, 0.93f, 0.95f, 1f);
            _codeStyle.focused.textColor = _codeStyle.normal.textColor;

            // The typed text is invisible; the colored copy is drawn on top of it.
            _inputStyle = new GUIStyle(_codeStyle);
            Color hidden = new Color(0f, 0f, 0f, 0f);
            _inputStyle.normal.textColor = hidden;
            _inputStyle.focused.textColor = hidden;
            _inputStyle.hover.textColor = hidden;
            _inputStyle.active.textColor = hidden;

            // Built from an empty style: any background here would cover the cursor and the selection.
            _colorStyle = new GUIStyle
            {
                font = _codeStyle.font,
                fontSize = _codeStyle.fontSize,
                wordWrap = false,
                richText = true,
                alignment = _codeStyle.alignment,
                padding = _codeStyle.padding,
                contentOffset = _codeStyle.contentOffset
            };
            _colorStyle.normal.textColor = _codeStyle.normal.textColor;
            _colorStyle.hover.textColor = _codeStyle.normal.textColor;

            _gutterStyle = new GUIStyle(EditorStyles.label)
            {
                fontSize = 12,
                alignment = TextAnchor.UpperRight,
                padding = new RectOffset(4, 6, 6, 6)
            };
            _gutterStyle.normal.textColor = TextMuted;

            _headerStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 12
            };
            _headerStyle.normal.textColor = AccentGold;

            _tabStyle = new GUIStyle(EditorStyles.toolbarButton)
            {
                fixedHeight = 22
            };

            _tabActiveStyle = new GUIStyle(EditorStyles.toolbarButton)
            {
                fixedHeight = 22,
                fontStyle = FontStyle.Bold
            };
        }

        private void OnGUI()
        {
            EnsureStyles();

            // Dark MonoDevelop-style background
            EditorGUI.DrawRect(new Rect(0, 0, position.width, position.height), BgWindow);

            EditorGUIUtility.SetIconSize(new Vector2(16, 16));
            HandleShortcuts();
            DrawToolbar();

            GUILayout.BeginHorizontal(GUILayout.ExpandHeight(true));
            DrawSidebar();
            DrawMainPane();
            GUILayout.EndHorizontal();

            DrawStatusBar();
            EditorGUIUtility.SetIconSize(Vector2.zero);
            hasUnsavedChanges = _editorBuffer != _savedSnapshot;
        }

        private void HandleShortcuts()
        {
            Event evt = Event.current;
            if (evt != null && evt.type == EventType.KeyDown && (evt.control || evt.command) &&
                (evt.keyCode == KeyCode.Z || evt.keyCode == KeyCode.Y))
            {
                if (evt.keyCode == KeyCode.Y || evt.shift) RedoText();
                else UndoText();
                evt.Use();
            }
            if (evt != null && evt.type == EventType.KeyDown && (evt.control || evt.command) && evt.keyCode == KeyCode.S)
            {
                SaveAndTranspile();
                evt.Use();
            }
        }

        private void DrawToolbar()
        {
            Rect bar = EditorGUILayout.BeginHorizontal(EditorStyles.toolbar, GUILayout.Height(28));
            EditorGUI.DrawRect(bar, BgToolbar);

            Texture2D icon = US4U67AssetLifecycle.GetOrCreatePaperIcon(32);
            GUILayout.Label(icon, GUILayout.Width(18), GUILayout.Height(18));
            GUILayout.Label("US4U67 Studio 0.5.2", _headerStyle, GUILayout.Width(140));

            bool isDirty = _editorBuffer != _savedSnapshot;
            string fileLabel = string.IsNullOrEmpty(_activeUsPath)
                ? "No script selected"
                : Path.GetFileName(_activeUsPath) + (isDirty ? " *" : "");

            GUILayout.Label(fileLabel, EditorStyles.toolbarButton, GUILayout.MinWidth(160));
            GUILayout.FlexibleSpace();

            GUI.enabled = !string.IsNullOrEmpty(_activeUsPath);
            if (GUILayout.Button(Iconed("SaveActive", "Save & Build"), EditorStyles.toolbarButton, GUILayout.Width(110)))
                SaveAndTranspile();

            if (GUILayout.Button(Iconed("Toolbar Plus", "Attach to Selected"), EditorStyles.toolbarButton, GUILayout.Width(140)))
                AttachToSelectedGameObject();

            if (GUILayout.Button(Iconed("Search Icon", "Open C#"), EditorStyles.toolbarButton, GUILayout.Width(85)))
                PingGeneratedCs();

            GUI.enabled = true;

            _useColors = GUILayout.Toggle(_useColors, "Colors", EditorStyles.toolbarButton, GUILayout.Width(55));

            if (GUILayout.Button(Iconed("back", "Undo"), EditorStyles.toolbarButton, GUILayout.Width(65)))
                UndoText();
            if (GUILayout.Button(Iconed("forward", "Redo"), EditorStyles.toolbarButton, GUILayout.Width(65)))
                RedoText();

            if (GUILayout.Button(Iconed("Refresh", "Refresh"), EditorStyles.toolbarButton, GUILayout.Width(80)))
                RefreshFileList();

            EditorGUILayout.EndHorizontal();
        }

        private void DrawSidebar()
        {
            Rect sideRect = EditorGUILayout.BeginVertical(GUILayout.Width(215), GUILayout.ExpandHeight(true));
            EditorGUI.DrawRect(sideRect, BgSidebar);

            GUILayout.Space(6);
            GUILayout.BeginHorizontal();
            GUILayout.Label("  PROJECT SCRIPTS (.js)", EditorStyles.miniBoldLabel);
            if (GUILayout.Button("+", EditorStyles.miniButton, GUILayout.Width(24)))
                US4U67MenuItems.CreateUnityScript();
            GUILayout.EndHorizontal();

            _searchFilter = EditorGUILayout.TextField(_searchFilter, EditorStyles.toolbarSearchField);
            GUILayout.Space(4);

            _sidebarScroll = GUILayout.BeginScrollView(_sidebarScroll);
            foreach (string path in _usFiles)
            {
                string fileName = Path.GetFileName(path);
                if (!string.IsNullOrEmpty(_searchFilter) &&
                    fileName.IndexOf(_searchFilter, StringComparison.OrdinalIgnoreCase) < 0)
                    continue;

                bool isActive = path == _activeUsPath;
                Rect row = GUILayoutUtility.GetRect(190, 24, GUILayout.ExpandWidth(true));
                if (isActive)
                    EditorGUI.DrawRect(row, BgActiveItem);

                if (Event.current.type == EventType.MouseDown && row.Contains(Event.current.mousePosition))
                {
                    string clicked = path;
                    EditorApplication.delayCall += () => TryOpen(clicked);
                    Event.current.Use();
                }

                Rect iconRect = new Rect(row.x + 6, row.y + 4, 16, 16);
                GUI.DrawTexture(iconRect, US4U67AssetLifecycle.GetOrCreatePaperIcon(32), ScaleMode.ScaleToFit, true);

                Rect labelRect = new Rect(row.x + 26, row.y + 4, row.width - 30, 16);
                GUI.Label(labelRect, fileName, EditorStyles.label);
            }
            GUILayout.EndScrollView();

            EditorGUILayout.EndVertical();
        }

        private void DrawMainPane()
        {
            EditorGUILayout.BeginVertical(GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));

            // Code area with line numbers (MonoDevelop style)
            Rect codeAreaRect = EditorGUILayout.BeginHorizontal(GUILayout.ExpandHeight(true));
            EditorGUI.DrawRect(codeAreaRect, BgEditor);

            _codeScroll = GUILayout.BeginScrollView(_codeScroll, GUILayout.ExpandHeight(true));
            GUILayout.BeginHorizontal();

            string lineNumbers = BuildLineNumbers(_editorBuffer);
            Rect gutterRect = GUILayoutUtility.GetRect(new GUIContent(lineNumbers), _gutterStyle, GUILayout.Width(44), GUILayout.ExpandHeight(true));
            EditorGUI.DrawRect(gutterRect, BgGutter);
            GUI.Label(gutterRect, lineNumbers, _gutterStyle);

            GUI.enabled = !string.IsNullOrEmpty(_activeUsPath);
            DrawCodeEditor();
            GUI.enabled = true;

            GUILayout.EndHorizontal();
            GUILayout.EndScrollView();
            EditorGUILayout.EndHorizontal();

            DrawSuggestions();

            // Bottom tabs: Diagnostics / Generated C#
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            if (GUILayout.Button(Iconed("UnityEditor.ConsoleWindow", $"Diagnostics ({_diagnostics.Count})"), _bottomTab == 0 ? _tabActiveStyle : _tabStyle, GUILayout.Width(130)))
                _bottomTab = 0;
            if (GUILayout.Button(Iconed("cs Script Icon", "Generated C#"), _bottomTab == 1 ? _tabActiveStyle : _tabStyle, GUILayout.Width(150)))
                _bottomTab = 1;
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();

            _bottomScroll = GUILayout.BeginScrollView(_bottomScroll, GUILayout.Height(140));
            if (_bottomTab == 0)
            {
                if (_diagnostics.Count == 0)
                {
                    EditorGUILayout.LabelField("No US4U67 diagnostics. Script looks clean.", EditorStyles.miniLabel);
                }
                else
                {
                    foreach (string diag in _diagnostics)
                        EditorGUILayout.LabelField(DiagnosticContent(diag), EditorStyles.wordWrappedMiniLabel);
                }
            }
            else
            {
                GUI.enabled = false;
                EditorGUILayout.TextArea(_generatedPreview, _codeStyle, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
                GUI.enabled = true;
            }
            GUILayout.EndScrollView();

            EditorGUILayout.EndVertical();
        }

        private void DrawCodeEditor()
        {
            // Very large files are shown without colors.
            bool colored = _useColors && _editorBuffer.Length < 12000;
            Color caret = GUI.skin.settings.cursorColor;
            Color selection = GUI.skin.settings.selectionColor;
            GUI.skin.settings.cursorColor = Color.white;
            // Hide Unity's own selection while colors are on, otherwise there would be two.
            GUI.skin.settings.selectionColor = colored ? new Color(0f, 0f, 0f, 0f) : new Color(0.16f, 0.42f, 0.85f, 1f);

            GUI.SetNextControlName("us4u67code");
            string typed = GUILayout.TextArea(_editorBuffer, colored ? _inputStyle : _codeStyle,
                GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            if (typed != _editorBuffer)
                Change(typed);
            GUI.skin.settings.cursorColor = caret;
            GUI.skin.settings.selectionColor = selection;

            TextEditor editor = CodeTextEditor();
            if (editor != null)
            {
                _cursor = editor.cursorIndex;
                _selection = editor.selectIndex;
            }

            if (colored && Event.current.type == EventType.Repaint)
            {
                if (_colorSource != _editorBuffer)
                {
                    _colorSource = _editorBuffer;
                    _colorText = US4U67Highlighter.Colorize(_editorBuffer);
                }
                Rect area = GUILayoutUtility.GetLastRect();
                GUI.Label(area, _colorText, _colorStyle);
                if (editor != null)
                    DrawSelection(area);
            }
        }

        // Unity draws the cursor; the selection is drawn here so the selected text can be white.
        private void DrawSelection(Rect area)
        {
            var content = new GUIContent(_editorBuffer);
            int from = Mathf.Clamp(Mathf.Min(_cursor, _selection), 0, _editorBuffer.Length);
            int to = Mathf.Clamp(Mathf.Max(_cursor, _selection), 0, _editorBuffer.Length);
            float height = _codeStyle.lineHeight;
            Color highlight = new Color(0.16f, 0.42f, 0.85f, 1f);
            var selected = new GUIStyle
            {
                font = _codeStyle.font,
                fontSize = _codeStyle.fontSize,
                richText = false,
                wordWrap = false
            };
            selected.normal.textColor = Color.white;
            selected.hover.textColor = Color.white;

            int start = from;
            while (start < to)
            {
                int end = _editorBuffer.IndexOf('\n', start);
                if (end < 0 || end > to)
                    end = to;

                Vector2 a = _codeStyle.GetCursorPixelPosition(area, content, start);
                Vector2 b = _codeStyle.GetCursorPixelPosition(area, content, end);
                var line = new Rect(a.x, a.y, Mathf.Max(4f, b.x - a.x), height);
                EditorGUI.DrawRect(line, highlight);
                GUI.Label(line, _editorBuffer.Substring(start, end - start), selected);
                start = end + 1;
            }
        }

        // Keeps the cursor blinking.
        private void OnInspectorUpdate()
        {
            Repaint();
        }

        private TextEditor CodeTextEditor()
        {
            if (GUI.GetNameOfFocusedControl() != "us4u67code")
                return null;
            return (TextEditor)GUIUtility.GetStateObject(typeof(TextEditor), GUIUtility.keyboardControl);
        }

        private void Change(string text)
        {
            double now = EditorApplication.timeSinceStartup;
            // Typing without pauses counts as one step.
            if (_undo.Count == 0 || now - _lastEdit > 0.7 || System.Math.Abs(text.Length - _editorBuffer.Length) != 1)
                _undo.Add(_editorBuffer);
            if (_undo.Count > 200)
                _undo.RemoveAt(0);
            _lastEdit = now;
            _redo.Clear();
            _editorBuffer = text;
        }

        private void Step(List<string> from, List<string> to)
        {
            if (from.Count == 0)
                return;

            to.Add(_editorBuffer);
            _editorBuffer = from[from.Count - 1];
            from.RemoveAt(from.Count - 1);
            _lastEdit = 0;

            TextEditor editor = CodeTextEditor();
            if (editor != null)
                editor.text = _editorBuffer;
            Repaint();
        }

        private void UndoText() { Step(_undo, _redo); }
        private void RedoText() { Step(_redo, _undo); }

        [Shortcut("US4U67 Studio/Undo", typeof(US4U67StudioWindow), KeyCode.Z, ShortcutModifiers.Action)]
        private static void UndoShortcut(ShortcutArguments args)
        {
            ((US4U67StudioWindow)args.context).UndoText();
        }

        [Shortcut("US4U67 Studio/Redo", typeof(US4U67StudioWindow), KeyCode.Y, ShortcutModifiers.Action)]
        private static void RedoShortcut(ShortcutArguments args)
        {
            ((US4U67StudioWindow)args.context).RedoText();
        }

        private void DrawSuggestions()
        {
            string prefix = US4U67Highlighter.WordBefore(_editorBuffer, _cursor);
            List<string> words = US4U67Highlighter.Suggest(_editorBuffer, prefix);

            EditorGUILayout.BeginHorizontal(GUILayout.Height(20));
            GUILayout.Label(words.Count > 0 ? "Suggestions:" : " ", EditorStyles.miniLabel, GUILayout.Width(80));
            foreach (string word in words)
                if (GUILayout.Button(word, EditorStyles.miniButton, GUILayout.ExpandWidth(false)))
                    Complete(prefix, word);
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();
        }

        private void Complete(string prefix, string word)
        {
            int start = _cursor - prefix.Length;
            if (start < 0 || _cursor > _editorBuffer.Length)
                return;

            Change(_editorBuffer.Substring(0, start) + word + _editorBuffer.Substring(_cursor));
            _cursor = start + word.Length;

            TextEditor editor = CodeTextEditor();
            if (editor != null)
            {
                editor.text = _editorBuffer;
                editor.cursorIndex = _cursor;
                editor.selectIndex = _cursor;
            }
            GUIUtility.ExitGUI();
        }

        private void DrawStatusBar()
        {
            Rect statusRect = EditorGUILayout.BeginHorizontal(EditorStyles.toolbar, GUILayout.Height(22));
            EditorGUI.DrawRect(statusRect, BgToolbar);
            GUILayout.Label(Iconed(_statusType == MessageType.Error ? "console.erroricon.sml" : "console.infoicon.sml", _statusMessage),
                EditorStyles.miniLabel, GUILayout.Height(18));
            GUILayout.FlexibleSpace();
            if (!string.IsNullOrEmpty(_activeUsPath))
                GUILayout.Label(_activeUsPath, EditorStyles.miniLabel);
            EditorGUILayout.EndHorizontal();
        }

        private void RefreshFileList()
        {
            _usFiles.Clear();
            string[] guids = AssetDatabase.FindAssets("", new[] { "Assets" });
            var seen = new HashSet<string>();

            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!string.IsNullOrEmpty(path) &&
                    path.EndsWith(".js", StringComparison.OrdinalIgnoreCase) &&
                    US4U67Transpiler.ShouldTranspile(path) &&
                    seen.Add(path))
                {
                    _usFiles.Add(path);
                }
            }
            _usFiles.Sort(StringComparer.OrdinalIgnoreCase);
        }

        private void LoadScript(string usAssetPath)
        {
            if (string.IsNullOrEmpty(usAssetPath) || !File.Exists(usAssetPath))
                return;

            _activeUsPath = usAssetPath.Replace("\\", "/");
            _editorBuffer = File.ReadAllText(_activeUsPath, Encoding.UTF8);
            _savedSnapshot = _editorBuffer;
            _undo.Clear(); // never undo into another file
            _redo.Clear();
            _diagnostics.Clear();

            string generatedPath = US4U67Transpiler.GetGeneratedCsPath(_activeUsPath);
            _generatedPreview = File.Exists(generatedPath)
                ? File.ReadAllText(generatedPath, Encoding.UTF8)
                : "// Generated C# bridge not created yet. Click 'Save & Build (Ctrl+S)'.";

            _statusMessage = $"Loaded {Path.GetFileName(_activeUsPath)}";
            _statusType = MessageType.Info;
        }

        private void SaveAndTranspile()
        {
            if (string.IsNullOrEmpty(_activeUsPath))
                return;

            _diagnostics.Clear();
            File.WriteAllText(_activeUsPath, _editorBuffer, new UTF8Encoding(false));
            _savedSnapshot = _editorBuffer;

            var messages = new List<string>();
            bool ok;
            string generatedCs;
            US4U67Diagnostics.Capture = messages;
            try
            {
                ok = US4U67Transpiler.TryTranspileToCSharp(_activeUsPath, _editorBuffer, out generatedCs);
            }
            finally
            {
                US4U67Diagnostics.Capture = null;
            }
            _diagnostics.AddRange(messages);
            hasUnsavedChanges = false;

            if (ok)
            {
                _generatedPreview = generatedCs;
                AssetDatabase.ImportAsset(_activeUsPath, ImportAssetOptions.Default);
                _diagnostics.Add($"[OK] Transpiled {Path.GetFileName(_activeUsPath)} -> {US4U67Transpiler.GetGeneratedCsPath(_activeUsPath)}");
                _statusMessage = "Saved & transpiled successfully.";
                _statusType = MessageType.Info;
            }
            else
            {
                if (File.Exists(US4U67Transpiler.GetGeneratedCsPath(_activeUsPath)))
                    _diagnostics.Insert(0, "[NOTE] The file was saved, but the game still uses the last version that transpiled.");
                AssetDatabase.ImportAsset(_activeUsPath, ImportAssetOptions.Default);
                _statusMessage = "Transpilation error — see Diagnostics / Console.";
                _statusType = MessageType.Error;
                _bottomTab = 0;
            }

            Repaint();
        }

        private void AttachToSelectedGameObject()
        {
            if (string.IsNullOrEmpty(_activeUsPath))
                return;

            GameObject go = Selection.activeGameObject;
            if (go == null)
            {
                _statusMessage = "Select a GameObject in the Hierarchy first.";
                return;
            }

            string generatedPath = US4U67Transpiler.GetGeneratedCsPath(_activeUsPath);
            MonoScript script = AssetDatabase.LoadAssetAtPath<MonoScript>(generatedPath);
            Type type = script != null ? script.GetClass() : null;

            if (type != null && typeof(Component).IsAssignableFrom(type))
            {
                Undo.AddComponent(go, type);
                _statusMessage = $"Attached {type.Name} to {go.name}.";
            }
            else
            {
                _statusMessage = "Component not compiled yet. Save & wait for Unity compile.";
            }
        }

        private void PingGeneratedCs()
        {
            if (string.IsNullOrEmpty(_activeUsPath))
                return;

            string generatedPath = US4U67Transpiler.GetGeneratedCsPath(_activeUsPath);
            var asset = AssetDatabase.LoadMainAssetAtPath(generatedPath);
            if (asset != null)
            {
                EditorGUIUtility.PingObject(asset);
                Selection.activeObject = asset;
            }
        }

        private static string BuildLineNumbers(string text)
        {
            int count = 1;
            if (!string.IsNullOrEmpty(text))
            {
                for (int i = 0; i < text.Length; i++)
                {
                    if (text[i] == '\n')
                        count++;
                }
            }

            var sb = new StringBuilder(count * 4);
            for (int i = 1; i <= count; i++)
                sb.AppendLine(i.ToString());
            return sb.ToString();
        }
    }
}