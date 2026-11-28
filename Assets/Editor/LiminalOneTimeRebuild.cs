using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class LiminalOneTimeRebuild
{
    static string Key => "LiminalEscape.RebuildLevelRosters.v22." + Application.dataPath;
    static LiminalOneTimeRebuild() { EditorApplication.update += Run; }
    static void Run()
    {
        if (EditorPrefs.GetBool(Key, false)) { EditorApplication.update -= Run; return; }
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorApplication.isPlaying = false;
            return;
        }
        EditorApplication.update -= Run;
        EditorPrefs.SetBool(Key, true);
        try { LiminalBuild.Build(); Debug.Log("Liminal Escape automatic scene repair complete."); }
        catch (System.Exception exception) { EditorPrefs.SetBool(Key, false); Debug.LogException(exception); }
    }
}
