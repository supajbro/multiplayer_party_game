using System;

namespace CaptureAndPromote
{
    public enum HighlightPriority { Low, Medium, High }

    /// <summary>Optional main-thread gameplay event reporting. Inactive captures cost no allocations.</summary>
    public static class CaptureHighlight
    {
        /// <summary>Optional standalone recorder receiver. Does not require Unity Editor.</summary>
        public static Action<string, HighlightPriority, string, string> RuntimeReceiver { get; set; }
#if UNITY_EDITOR
        public static Action<string, HighlightPriority, string, string> Receiver { get; set; }
        public static bool IsCapturing => Receiver != null || RuntimeReceiver != null;
#else
        public static bool IsCapturing => RuntimeReceiver != null;
#endif

        public static void Mark(string label, HighlightPriority priority = HighlightPriority.Medium,
            string category = "Gameplay", string description = "")
        {
            try { RuntimeReceiver?.Invoke(label, priority, category, description); }
            catch (Exception exception) { UnityEngine.Debug.LogWarning("Runtime capture highlight failed. " + exception.Message); }
#if UNITY_EDITOR
            try { Receiver?.Invoke(label, priority, category, description); }
            catch (Exception exception) { UnityEngine.Debug.LogWarning("Capture highlight failed. " + exception.Message); }
#endif
        }
    }
}
