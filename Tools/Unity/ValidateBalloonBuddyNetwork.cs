using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class ValidateBalloonBuddyNetwork
{
    static ValidateBalloonBuddyNetwork() { EditorApplication.playModeStateChanged += Changed; }
    public static void Run()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        SessionState.SetBool("BalloonBuddyNetworkProbe",true);
        EditorApplication.EnterPlaymode();
    }
    static void Changed(PlayModeStateChange state)
    {
        if(state!=PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("BalloonBuddyNetworkProbe",false))return;
        SessionState.SetBool("BalloonBuddyNetworkProbe",false);
        // The isolated project may finish an asynchronous define-symbol rebuild
        // while the sockets are running. Keep that reload from destroying the probe.
        EditorApplication.LockReloadAssemblies();
        var go=new GameObject("Balloon Buddy multiplayer verification");go.AddComponent<BalloonBuddyNetworkProbe>();
    }
}
