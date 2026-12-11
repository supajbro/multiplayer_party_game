using System;

namespace CouchGuys.Integrations
{
    /// <summary>Optional main-thread capture hooks for Editor and standalone recording.</summary>
    public static class CaptureAndPromoteEvents
    {
        public static Action<string, string> RuntimeReceiver;
#if UNITY_EDITOR
        public static Action<string, string> Receiver;
#endif
        public static void Report(string label, string category)
        {
            try { RuntimeReceiver?.Invoke(label, category); }
            catch (Exception exception) { UnityEngine.Debug.LogWarning("Runtime capture event failed. " + exception.Message); }
#if UNITY_EDITOR
            try { Receiver?.Invoke(label, category); }
            catch (Exception exception) { UnityEngine.Debug.LogWarning("Capture event hook failed. " + exception.Message); }
#endif
        }
    }
}
