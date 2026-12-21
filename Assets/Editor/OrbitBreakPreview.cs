using System.IO;
using UnityEditor;
using UnityEngine;

internal static class OrbitBreakPreview
{
    private const string PreviewRequest = "Library/OrbitBreakPreview.request";

    [InitializeOnLoadMethod]
    private static void CheckPreviewRequest()
    {
        if (File.Exists(PreviewRequest))
            EditorApplication.update += OpenRequestedPreview;
    }

    private static void OpenRequestedPreview()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            return;

        if (EditorApplication.isPlaying)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                EditorApplication.ExitPlaymode();
            return;
        }

        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        EditorApplication.update -= OpenRequestedPreview;
        if (!File.Exists(PreviewRequest))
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
