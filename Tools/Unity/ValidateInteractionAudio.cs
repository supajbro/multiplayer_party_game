// Copy into an isolated batch project's Assets/Editor. Never installed in the game project.
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using CouchGuys.Feedback;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class ValidateInteractionAudio
{
    private static IEnumerator s_probe;
    private static double s_deadline;
    private static string Report => Path.GetFullPath("../UnityAudioValidation.txt");
    static ValidateInteractionAudio()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("AudioProbe", false)) return;
            SessionState.SetBool("AudioProbe", false);
            s_probe = Probe(); s_deadline = EditorApplication.timeSinceStartup + 45;
            EditorApplication.update += Tick;
        };
    }

    public static void Run()
    {
        File.WriteAllText(Report, "Isolated headless Unity audio import and lifecycle validation\n");
        SessionState.SetBool("AudioProbe", true);
        EditorApplication.EnterPlaymode();
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        File.AppendAllText(Report, "PASS: " + message + "\n");
    }

    private static void Tick()
    {
        try
        {
            if (EditorApplication.timeSinceStartup > s_deadline) throw new TimeoutException("Audio probe timed out");
            if (s_probe.MoveNext()) return;
            File.AppendAllText(Report, "SUCCESS\n");
            EditorApplication.update -= Tick; EditorApplication.Exit(0);
        }
        catch (Exception ex)
        {
            File.AppendAllText(Report, "FAIL: " + ex + "\n");
            Debug.LogException(ex); EditorApplication.Exit(1);
        }
    }

    private static InteractionAudioVoice[] Voices() => Object.FindObjectsByType<InteractionAudioVoice>(FindObjectsSortMode.None);
    private static AudioSource Source(InteractionAudioVoice voice) => voice.GetComponent<AudioSource>();
    private static IEnumerator Probe()
    {
        var settings = Resources.Load<InteractionAudioSettings>("Audio/InteractionAudioSettings");
        Check(settings != null && settings.VoicePrefab != null, "Resources settings reference a saved voice prefab");
        Check(settings.Cues.Length == Enum.GetValues(typeof(InteractionCue)).Length, "Every cue has an Inspector entry");
        foreach (InteractionCue cue in Enum.GetValues(typeof(InteractionCue)))
        {
            var profile = settings.Find(cue);
            Check(profile?.Clip != null && profile.Clip.frequency == 44100 && profile.Clip.channels == 1,
                cue + " imports as a valid 44.1 kHz mono clip");
        }
        var saved = settings.VoicePrefab.GetComponent<AudioSource>();
        Check(saved != null && !saved.playOnAwake && saved.dopplerLevel == 0, "Saved voice source is configured without autoplay or Doppler");
        var owner = new GameObject("Loop owner");
        owner.AddComponent<AudioListener>();
        InteractionAudioVoice.Play(InteractionCue.Hit, Vector3.zero, 1f, true);
        Check(Voices().Length == 1 && Source(Voices()[0]).spatialBlend == 0f, "Owner feedback plays through a local voice");
        InteractionAudioVoice loop = null;
        InteractionAudioVoice.SetLoop(ref loop, InteractionCue.ThrowCharge, owner.transform, true);
        var original = loop;
        Check(loop != null && Source(loop).loop && Source(loop).spatialBlend == 1f, "World loop uses a saved spatial voice");
        InteractionAudioVoice.SetLoop(ref loop, InteractionCue.ThrowCharge, owner.transform, true, .5f);
        Check(loop == original, "Repeated state updates reuse the same loop voice");
        loop.SetPitch(1.5f);
        Check(Mathf.Approximately(Source(loop).pitch, 1.5f), "Charge pitch can rise with progress");
        InteractionAudioVoice.SetLoop(ref loop, InteractionCue.ThrowCharge, owner.transform, false);
        Check(loop == null, "Cancellation clears the presenter's voice handle immediately");
        float until = Time.realtimeSinceStartup + .4f;
        while (Time.realtimeSinceStartup < until) yield return null;
        Check(original == null && Voices().Length == 0, "Cancelled loop fades away and one-shot expires");
        InteractionAudioVoice.SetLoop(ref loop, InteractionCue.GrapplePull, owner.transform, true);
        original = loop;
        Object.Destroy(owner);
        until = Time.realtimeSinceStartup + .4f;
        while (Time.realtimeSinceStartup < until) yield return null;
        Check(original == null, "Destroying the actor cleans up its loop");
        var healingProfile = settings.Find(InteractionCue.HealingUse);
        var fallback = healingProfile.Clip;
        healingProfile.Clip = null;
        var use = InteractionAudioVoice.PlayClip(settings.Find(InteractionCue.Reboot).Clip, Vector3.zero);
        Check(use != null && Source(use).clip == settings.Find(InteractionCue.Reboot).Clip,
            "Serialized healing clips override the shared profile, even with no fallback clip");
        healingProfile.Clip = fallback;
        use.Stop();
        until = Time.realtimeSinceStartup + .4f;
        while (Time.realtimeSinceStartup < until) yield return null;
        Check(use == null, "Cancelling a healing use fades and destroys its sound voice");
        for (int i = 0; i < settings.MaximumVoices + 12; i++)
            InteractionAudioVoice.Play(InteractionCue.Reboot, Vector3.zero);
        Check(Voices().Length == settings.MaximumVoices, "Crowded interactions respect the global voice limit");
        foreach (var voice in Voices()) Object.Destroy(voice.gameObject);
        yield return null;
        var listener = new GameObject("Culling listener");
        typeof(InteractionAudioVoice).GetMethod("SetListener", BindingFlags.NonPublic | BindingFlags.Static)
            .Invoke(null, new object[] { listener.transform });
        InteractionAudioVoice.Play(InteractionCue.Grab, Vector3.one * 1000);
        Check(Voices().Length == 0, "Inaudible distant world cues do not allocate voices");
        InteractionAudioVoice.Play(InteractionCue.Hit, Vector3.one * 1000, 1f, true);
        Check(Voices().Length == 1, "Local feedback bypasses world-distance culling");
        Object.Destroy(listener);
    }
}
