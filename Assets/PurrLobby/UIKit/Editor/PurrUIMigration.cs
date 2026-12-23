using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace PurrNet.Lobby.UI.Editor
{
    /// <summary>
    /// Points a project's own lobby screens at PurrLobby's UI instead of PurrUI, which PurrLobby 1.x was built on.
    /// </summary>
    public static class PurrUIMigration
    {
        // PurrNet.Lobby.UI.Editor/PurrUIGuids.txt: "<PurrUI's GUID> <PurrLobby's GUID>" on each line
        const string TABLE_GUID = "15e9d3354ed5c569776f811a192ac1dc";

        // PurrUI.Runtime.asmdef
        const string RUNTIME_GUID = "fa956321508a2aa4da8596c3e41eb158";

        static readonly Regex _guid = new(@"\b[0-9a-f]{32}\b", RegexOptions.Compiled);
        static readonly Regex _classId = new(@"PurrUI\.(HeroUI\.)?Runtime::PurrNet\.UI\.(HeroUI\.)?", RegexOptions.Compiled);
        static readonly Regex _typeName = new(@"PurrNet\.UI\.(HeroUI\.)?(\w+), PurrUI\.(HeroUI\.)?Runtime", RegexOptions.Compiled);
        static readonly Regex _using = new(@"^(\uFEFF?[ \t]*using )PurrNet\.UI(\.HeroUI)?;", RegexOptions.Compiled | RegexOptions.Multiline);

        [MenuItem("Tools/PurrNet/PurrLobby/Move Screens Off PurrUI...")]
        static void Open()
        {
            var picked = EditorUtility.OpenFolderPanel("The folder with your own lobby screens", "Assets", "");
            if (string.IsNullOrEmpty(picked))
                return;

            var root = Path.GetFullPath(Application.dataPath) + Path.DirectorySeparatorChar;
            var folder = Path.GetFullPath(picked) + Path.DirectorySeparatorChar;
            if (!folder.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            {
                EditorUtility.DisplayDialog("Move screens off PurrUI", "Pick a folder inside this project's Assets folder.", "OK");
                return;
            }

            if (!EditorUtility.DisplayDialog("Move screens off PurrUI",
                    "This rewrites the scripts, prefabs and scenes in the folder you picked, so they use PurrLobby's UI instead of PurrUI. " +
                    "Commit your project first: there is no undo.", "Rewrite", "Cancel"))
                return;

            var changed = Migrate(folder);
            Debug.Log(changed.Count == 0
                ? "Nothing in that folder uses PurrUI."
                : $"{changed.Count} files now use PurrLobby's UI:\n{string.Join("\n", changed)}");
        }

        /// <summary>Rewrites every script, prefab, scene and asset in the folder that uses PurrUI. Returns the changed files.</summary>
        public static List<string> Migrate(string folder)
        {
            var changed = new List<string>();
            var table = Table();

            foreach (var path in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
            {
                var kind = Path.GetExtension(path).ToLowerInvariant();
                if (kind is not (".cs" or ".prefab" or ".unity" or ".asset" or ".asmdef"))
                    continue;

                var bytes = File.ReadAllBytes(path);
                if (Array.IndexOf(bytes, (byte)0) >= 0)
                    continue; // saved as binary

                // the file's own byte order mark stays part of the text
                var encoding = new UTF8Encoding(false);
                var before = encoding.GetString(bytes);
                var after = Convert(before, kind, table);
                if (after == before)
                    continue;

                File.WriteAllBytes(path, encoding.GetBytes(after));
                changed.Add(path);
            }

            if (changed.Count > 0)
                AssetDatabase.Refresh();
            return changed;
        }

        internal static string Convert(string text, string kind, IReadOnlyDictionary<string, string> table)
        {
            if (kind == ".cs")
                return _using.Replace(text, "$1PurrNet.Lobby.UI;");

            text = _guid.Replace(text, m => table.TryGetValue(m.Value, out var guid) ? guid : m.Value);
            if (kind == ".asmdef")
                return OneReference(text.Replace("\"PurrUI.Runtime\"", "\"PurrNet.Lobby.UI\"").Replace("\"PurrUI.HeroUI.Runtime\"", "\"PurrNet.Lobby.UI\""), table);

            text = _classId.Replace(text, "PurrNet.Lobby.UI::PurrNet.Lobby.UI.");
            return _typeName.Replace(text, "PurrNet.Lobby.UI.$2, PurrNet.Lobby.UI");
        }

        // PurrUI was two assemblies and PurrLobby's UI is one: an assembly that referenced both would name it twice, which Unity refuses
        static string OneReference(string text, IReadOnlyDictionary<string, string> table)
        {
            foreach (var reference in new[] { "\"PurrNet.Lobby.UI\"", $"\"GUID:{table[RUNTIME_GUID]}\"" })
            {
                var first = text.IndexOf(reference, StringComparison.Ordinal);
                if (first < 0)
                    continue;
                var rest = first + reference.Length;
                text = text[..rest] + Regex.Replace(text[rest..], @",\s*" + Regex.Escape(reference), "");
            }

            return text;
        }

        internal static Dictionary<string, string> Table()
        {
            var table = new Dictionary<string, string>();
            var asset = AssetDatabase.LoadAssetAtPath<TextAsset>(AssetDatabase.GUIDToAssetPath(TABLE_GUID));
            foreach (var line in asset.text.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                var pair = line.Trim().Split(' ');
                if (pair.Length == 2)
                    table[pair[0]] = pair[1];
            }

            return table;
        }
    }
}
