using OpenMMORPG.Setup;
using UnityEditor;
using UnityEngine;

namespace MultiplayerARPG.Demo.EditorTools
{
    /// <summary>
    /// When Play is pressed in a demo scene, checks what the demo needs from the project before it starts, and offers
    /// to fix what is missing: first the kit's tags and layers (<see cref="ProjectSettingsCheck"/>, from Import
    /// Project Settings), then the demo's scenes in the scene list (<see cref="DemoSceneList"/>). Either can be
    /// skipped. Cancelling one, or starting the settings import, stops Play and skips the other.
    /// Nothing is asked in batch mode.
    /// </summary>
    [InitializeOnLoad]
    internal static class DemoPlayCheck
    {
        static DemoPlayCheck()
        {
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.ExitingEditMode || Application.isBatchMode || !DemoSceneList.IsDemoSceneOpen())
                return;
            if (!ProjectSettingsCheck.AskBeforePlay() || !DemoSceneList.AskBeforePlay())
                EditorApplication.isPlaying = false;
        }
    }
}
