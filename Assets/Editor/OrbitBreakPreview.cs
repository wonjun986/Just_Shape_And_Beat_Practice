using System.IO;
using UnityEditor;
using UnityEngine;

internal static class OrbitBreakPreview
{
    private const string PreviewRequest = "Library/OrbitBreakPreview.request";
    private static double nextCheck;

    [InitializeOnLoadMethod]
    private static void CheckPreviewRequest()
    {
        EditorApplication.update -= OpenRequestedPreview;
        EditorApplication.update += OpenRequestedPreview;
    }

    private static void OpenRequestedPreview()
    {
        if (EditorApplication.timeSinceStartup < nextCheck)
            return;
        nextCheck = EditorApplication.timeSinceStartup + .5;

        if (!File.Exists(PreviewRequest) || EditorApplication.isCompiling || EditorApplication.isUpdating)
            return;

        if (EditorApplication.isPlaying)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                EditorApplication.ExitPlaymode();
            return;
        }

        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        File.Delete(PreviewRequest);
        StartDemo();
    }

    [MenuItem("Tools/Orbit Break/Start Demo")]
    private static void StartDemo()
    {
        EditorApplication.ExecuteMenuItem("Window/General/Game");
        if (Application.isPlaying)
        {
            OrbitBreakDemo.Launch();
            return;
        }

        if (!EditorApplication.isPlayingOrWillChangePlaymode)
            EditorApplication.EnterPlaymode();
    }
}
