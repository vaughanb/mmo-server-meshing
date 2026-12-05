using System.Linq;
using MultiplayerARPG;
using MultiplayerARPG.MMO;
using NUnit.Framework;
using OpenMMORPG.Tests;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace OpenMMORPG.Demo.Tests
{
    /// <summary>
    /// Both demo home screens open on the same title screen: the logo with Play, Settings and
    /// Quit. Play goes to the character list in singleplayer and to the server list in the MMO,
    /// and the Back buttons there return to the title rather than quitting.
    /// </summary>
    [Category(TestCategories.Content)]
    public class DemoTitleScreenTests
    {
        private const string Singleplayer = "CanvasHomeSingleplayer.prefab";
        private const string Mmo = "CanvasHome.prefab";

        private static GameObject LoadHomePrefab(string file)
        {
            string path = DemoTestPaths.Root + "/Prefabs/UI/Home/" + file;
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.That(prefab, Is.Not.Null, path + " is missing.");
            return prefab;
        }

        private static Button FindButton(GameObject root, string path)
        {
            Transform found = root.transform.Find(path);
            Assert.That(found, Is.Not.Null, root.name + " has no " + path + ".");
            Button button = found.GetComponent<Button>();
            Assert.That(button, Is.Not.Null, path + " has no Button.");
            return button;
        }

        /// <summary>Whether a click calls <paramref name="method"/> on <paramref name="target"/>.</summary>
        private static bool Calls(Button button, Object target, string method)
        {
            for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
            {
                if (button.onClick.GetPersistentTarget(i) == target && button.onClick.GetPersistentMethodName(i) == method)
                    return true;
            }
            return false;
        }

        /// <summary>The object argument of the click's call to <paramref name="method"/>, read from the serialized event.</summary>
        private static Object ObjectArgument(Button button, string method)
        {
            SerializedProperty calls = new SerializedObject(button).FindProperty("m_OnClick.m_PersistentCalls.m_Calls");
            for (int i = 0; i < calls.arraySize; i++)
            {
                SerializedProperty call = calls.GetArrayElementAtIndex(i);
                if (call.FindPropertyRelative("m_MethodName").stringValue == method)
                    return call.FindPropertyRelative("m_Arguments.m_ObjectArgument").objectReferenceValue;
            }
            return null;
        }

        [Test]
        public void TitleScreenShowsTheLogoAndItsMenu()
        {
            GameObject title = LoadHomePrefab("UITitleScreen.prefab");
            Assert.That(title.GetComponent<UIBase>(), Is.Not.Null, "UITitleScreen needs a UIBase so the home history can show it.");
            Transform logo = title.transform.Find("Title/Logo");
            Assert.That(logo, Is.Not.Null, "UITitleScreen has no Title/Logo.");
            Assert.That(logo.GetComponent<Image>().sprite, Is.Not.Null, "The title screen's logo has no sprite.");
            FindButton(title, "Menu/ButtonPlay");
            FindButton(title, "Menu/ButtonSettings");
            Button quit = FindButton(title, "Menu/ButtonQuit");
            Assert.That(quit.GetComponent<HideInWebBuilds>(), Is.Not.Null, "Quit does nothing in a browser, so it must hide in web builds.");
        }

        [TestCase(Singleplayer)]
        [TestCase(Mmo)]
        public void HomeOpensOnTheTitleScreen(string file)
        {
            GameObject canvas = LoadHomePrefab(file);
            UIHistory history = canvas.GetComponent<UIHistory>();
            Assert.That(history, Is.Not.Null, file + " has no UIHistory.");
            Assert.That(history.firstUI, Is.Not.Null, file + " has no first UI.");
            Assert.That(history.firstUI.name, Is.EqualTo("UITitleScreen"), file + " must open on the title screen.");
            Assert.That(history.firstUI.transform.parent, Is.EqualTo(canvas.transform), "The title screen must be in " + file + ".");

            UIBase settings = canvas.GetComponentsInChildren<UIBase>(true).FirstOrDefault(u => u.name == "UISettingDialog");
            Assert.That(settings, Is.Not.Null, file + " needs a settings dialog for the title's Settings button.");
            Assert.That(Calls(FindButton(history.firstUI.gameObject, "Menu/ButtonSettings"), settings, "Show"), "Settings must show the settings dialog.");

            Assert.That(Calls(FindButton(history.firstUI.gameObject, "Menu/ButtonQuit"), history, "OnClickExit"), "Quit must call OnClickExit.");
        }

        [Test]
        public void SingleplayerPlayOpensTheCharacterListAndBackReturnsToTheTitle()
        {
            GameObject canvas = LoadHomePrefab(Singleplayer);
            UISceneHome home = canvas.GetComponent<UISceneHome>();
            Assert.That(home, Is.Not.Null, Singleplayer + " has no UISceneHome.");
            Assert.That(Calls(FindButton(home.firstUI.gameObject, "Menu/ButtonPlay"), home, "OnClickSinglePlayer"), "Play must call OnClickSinglePlayer.");
            Assert.That(home.uiCharacterList, Is.Not.Null, "UISceneHome.uiCharacterList must be set for Play to open it.");

            Button back = FindButton(canvas, "UICharacterList/ButtonBack");
            Assert.That(Calls(back, home, "Back"), "The character list's Back must return to the title.");
            Assert.That(Calls(back, home, "OnClickExit"), Is.False, "The character list's Back must not quit.");
        }

        [Test]
        public void MmoPlayOpensTheServerListAndLeavingAServerReturnsToIt()
        {
            GameObject canvas = LoadHomePrefab(Mmo);
            UIMmoSceneHome home = canvas.GetComponent<UIMmoSceneHome>();
            Assert.That(home, Is.Not.Null, Mmo + " has no UIMmoSceneHome.");
            UIBase serverList = canvas.transform.Find("UIServerList")?.GetComponent<UIBase>();
            Assert.That(serverList, Is.Not.Null, Mmo + " has no UIServerList.");

            Button play = FindButton(home.firstUI.gameObject, "Menu/ButtonPlay");
            Assert.That(Calls(play, home, "Next"), "Play must call Next.");
            Assert.That(ObjectArgument(play, "Next"), Is.EqualTo(serverList), "Play must open the server list.");
            Assert.That(home.uiServerList, Is.EqualTo(serverList), "Leaving a server must return to the server list, not the title.");

            foreach (string path in new[] { "UIServerList/ButtonExit", "UIRegister/ButtonExit" })
            {
                Button back = FindButton(canvas, path);
                Assert.That(Calls(back, home, "Back"), path + " must go back.");
                Assert.That(Calls(back, home, "OnClickExit"), Is.False, path + " must not quit.");
            }
        }
    }
}
