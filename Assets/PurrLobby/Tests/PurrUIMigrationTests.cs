using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PurrNet.Lobby.UI;
using PurrNet.Lobby.UI.Editor;
using UnityEditor;
using UnityEngine;

namespace PurrNet.Lobby.Tests
{
    public class PurrUIMigrationTests
    {
        const string RUNTIME = "fa956321508a2aa4da8596c3e41eb158";
        const string HERO_UI = "a59886bb7efdbe44b830034a4cca4657";

        [Test]
        public void ScriptsUsePurrLobbysNamespace()
        {
            var after = PurrUIMigration.Convert("\uFEFFusing PurrNet.UI;\nusing PurrNet.UI.HeroUI;\nusing UnityEngine.UI;\n", ".cs", PurrUIMigration.Table());
            Assert.AreEqual("\uFEFFusing PurrNet.Lobby.UI;\nusing PurrNet.Lobby.UI;\nusing UnityEngine.UI;\n", after);
        }

        [Test]
        public void AnAssemblyThatReferencedBothPurrUIAssembliesNamesTheOneOnce()
        {
            var before = $"{{ \"references\": [ \"GUID:{RUNTIME}\", \"Mine\", \"GUID:{HERO_UI}\" ] }}";
            var table = PurrUIMigration.Table();
            Assert.AreEqual($"{{ \"references\": [ \"GUID:{table[RUNTIME]}\", \"Mine\" ] }}", PurrUIMigration.Convert(before, ".asmdef", table));

            before = "{ \"references\": [ \"PurrUI.Runtime\", \"PurrUI.HeroUI.Runtime\" ] }";
            Assert.AreEqual("{ \"references\": [ \"PurrNet.Lobby.UI\" ] }", PurrUIMigration.Convert(before, ".asmdef", table));
        }

        [Test]
        public void EveryAssetInTheTableIsInPurrLobby()
        {
            var table = PurrUIMigration.Table();
            Assert.Greater(table.Count, 50);
            var missing = table.Values.Where(guid => string.IsNullOrEmpty(AssetDatabase.GUIDToAssetPath(guid))).ToArray();
            Assert.IsEmpty(missing);
        }

        [Test]
        public void AScreenBuiltOnPurrUIOpensWithPurrLobbysComponents()
        {
            const string folder = "Assets/PurrUIMigrationTest";
            Directory.CreateDirectory(folder);
            try
            {
                // one of PurrLobby's own templates, written the way a project on PurrUI saved it
                var table = PurrUIMigration.Table();
                var back = table.Where(p => p.Key != HERO_UI).ToDictionary(p => p.Value, p => p.Key);
                var template = AssetDatabase.FindAssets("Button-Primary t:Prefab").Select(AssetDatabase.GUIDToAssetPath).First(p => p.Contains("/UIKit/"));
                var old = Regex.Replace(File.ReadAllText(template), @"\b[0-9a-f]{32}\b", m => back.TryGetValue(m.Value, out var guid) ? guid : m.Value)
                    .Replace("PurrNet.Lobby.UI::PurrNet.Lobby.UI.", "PurrUI.Runtime::PurrNet.UI.");
                var screen = folder + "/Screen.prefab";
                File.WriteAllText(screen, old);

                var changed = PurrUIMigration.Migrate(folder);

                Assert.AreEqual(1, changed.Count);
                StringAssert.DoesNotContain("PurrUI", File.ReadAllText(screen));
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(screen);
                Assert.IsNotNull(prefab.GetComponentInChildren<ButtonElement>(true));
                Assert.AreEqual(0, prefab.GetComponentsInChildren<Transform>(true).Sum(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject)));
                Assert.IsEmpty(PurrUIMigration.Migrate(folder), "a second run has nothing left to do");
            }
            finally
            {
                AssetDatabase.DeleteAsset(folder);
            }
        }

        [Test]
        public void NoPrefabOfPurrLobbyHasAMissingScript()
        {
            var root = Path.GetDirectoryName(Path.GetDirectoryName(AssetDatabase.GUIDToAssetPath(AssetDatabase.FindAssets("PurrNet.Lobby.Runtime t:asmdef").First())))!.Replace('\\', '/');
            var broken = AssetDatabase.FindAssets("t:Prefab", new[] { root }).Select(AssetDatabase.GUIDToAssetPath)
                .Where(path => AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentsInChildren<Transform>(true)
                    .Any(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) > 0)).ToArray();
            Assert.IsEmpty(broken);
        }
    }
}
