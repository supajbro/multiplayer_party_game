#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using CouchGuys.Gameplay.Delivery;
using CouchGuys.Gameplay.Shop;
using CouchGuys.Gameplay.Vehicles;
using CouchGuys.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace CouchGuys.Testing
{
    // Batch entry point. SessionState survives the domain reload on entering Play mode.
    public static class SuburbsPlaytest
    {
        public const string Key = "CouchGuys.SuburbsPlaytest";
        public const string WindowKey = Key + ".Window";
        public static int Follow;
        public static float Zoom = 1f;
        public static AITestController.Result Live { get; internal set; }
        public static AITestController.Sample Latest { get; internal set; }
        public static void ResetMonitor()
        {
            Live = null;
            Latest = null;
        }
        public static void Run()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Batch mode only");
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-playtestConfig");
            if (index < 0) throw new ArgumentException("Missing -playtestConfig");
            string path = Path.GetFullPath(args[index + 1]);
            SessionState.SetString(Key, path);
            EditorSceneManager.OpenScene("Assets/Scenes/AITest.unity");
            EditorApplication.EnterPlaymode();
        }
    }

    public sealed partial class AITestController
    {
        private Trial m_playtest;

        private void Awake()
        {
            string path = SessionState.GetString(SuburbsPlaytest.Key, "");
            if (path.Length == 0) return;
            bool window = SessionState.GetString(SuburbsPlaytest.WindowKey, "") == path;
            if (!window && !Application.isBatchMode) return;
            SessionState.EraseString(SuburbsPlaytest.Key);
            try
            {
                m_playtest = new Trial(this, path, window);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                if (window) EditorApplication.ExitPlaymode();
                else EditorApplication.Exit(2);
            }
        }

        [Serializable]
        public sealed class Options
        {
            public int seed, timeout, stall;
            public string mode, profile;
            public bool capture;
        }

        [Serializable]
        public sealed class Result
        {
            public string outcome, reason, phase, mode, profile, ride;
            public int seed, actualSeed, deliveries, failed, chapterCount, stages, balance, errors, editorErrors, samples;
            public bool chapterComplete, summit;
            public float seconds, worstFrameMs;
        }

        [Serializable]
        public sealed class Sample
        {
            public float seconds, remaining, distance = -1;
            public int id, tier, balance;
            public string phase, destination, status;
            public Vector3 couch, target;
            public Vector3[] positions = new Vector3[4];
            public string[] actions = new string[4];
            public float[] health = new float[4];
            public string[] paths = new string[4];
        }

        private sealed class Trial
        {
            private readonly AITestController scene;
            private readonly Options options;
            private readonly Result result;
            private readonly string folder;
            private readonly DeliveryManager jobs;
            private readonly float dialogueRange;
            private readonly DebugCouchBotController[] bots = new DebugCouchBotController[4];
            private readonly bool window;
            private readonly float started;
            private SuburbsChapterManager chapter;
            private DeliveryNPC dispatcher;
            private WeaponShopTerminal terminal;
            private FlameCouchController ride;
            private float nextSample, progress, best, nextCapture;
            private int active, failuresAtStart, previousTier, chapterBefore, balanceBefore, reward, lastFailure;
            private bool ready, finished, purchased, seated;
            private string firstError;

            internal Trial(AITestController scene, string path, bool window)
            {
                this.window = window;
                started = window ? Time.unscaledTime : Time.realtimeSinceStartup;
                this.scene = scene;
                folder = Path.GetDirectoryName(path);
                options = JsonUtility.FromJson<Options>(File.ReadAllText(path));
                jobs = scene.m_deliveryManager;
                dialogueRange = new SerializedObject(jobs).FindProperty("m_dialogueMaximumDistance").floatValue;
                result = new Result { seed = options.seed, mode = options.mode, profile = options.profile };
                var generator = new SerializedObject(scene.m_generator);
                generator.FindProperty("m_useRandomSeed").boolValue = false;
                generator.FindProperty("m_seed").intValue = options.seed;
                generator.ApplyModifiedPropertiesWithoutUndo();
                UnityEngine.Random.InitState(options.seed);
                Phase("startup");
                if (window) SuburbsPlaytest.Live = result;
                else Application.targetFrameRate = 60;
                Application.logMessageReceived += OnLog;
            }

            private void OnLog(string message, string stack, LogType type)
            {
                if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
                if (stack.Contains("UnityEditor.Search.SearchDatabase"))
                {
                    result.editorErrors++;
                    return;
                }
                result.errors++;
                firstError ??= message;
            }

            private void Event(string message)
            {
                File.AppendAllText(Path.Combine(folder, "events.txt"), $"{result.seconds:F1}s {message}\n");
                Debug.Log("[Playtest] " + message);
            }

            private void Phase(string value)
            {
                if (result.phase == value) return;
                result.phase = value;
                best = float.PositiveInfinity;
                progress = result.seconds;
                Event(value);
            }

            private void Measure(float distance)
            {
                if (distance >= best - 1f) return;
                best = distance;
                progress = result.seconds;
            }

            internal void Tick()
            {
                if (finished) return;
                try
                {
                    result.seconds = (window ? Time.unscaledTime : Time.realtimeSinceStartup) - started;
                    // Scene replacement can unload this controller between telemetry samples.
                    if (seated && ride != null && (ride.Phase == FlameCouchRidePhase.Arrived || ride.IsTransferring))
                    {
                        result.ride = ride.Phase.ToString();
                        result.summit = true;
                        End("passed", "Summit ride reached " + result.ride);
                        return;
                    }
                    if (ready) result.worstFrameMs = Mathf.Max(result.worstFrameMs, Time.unscaledDeltaTime * 1000);
                    if (result.seconds < nextSample) return;
                    nextSample = result.seconds + .5f;
                    if (result.seconds >= options.timeout) { End("timeout", "Run time limit"); return; }
                    if (!ready)
                    {
                        if (scene.m_team.Count != 4)
                        {
                            if (result.seconds > 120) End("error", firstError ?? "Team failed to spawn");
                            return;
                        }
                        result.actualSeed = scene.m_generator.CurrentSeed;
                        if (result.actualSeed != options.seed)
                            Event($"Generator selected repair seed {result.actualSeed}");
                        chapter = jobs.GetComponent<SuburbsChapterManager>();
                        if (chapter == null || !chapter.IsServerInitialized)
                        { End("error", "No active Suburbs chapter"); return; }
                        result.stages = chapter.StageCount;
                        for (int i = 0; i < 4; i++)
                            bots[i] = scene.m_team[i].GetComponent<DebugCouchBotController>();
                        failuresAtStart = jobs.DeliveryFailureSequence;
                        ready = true;
                        Phase("dispatch");
                    }
                    result.chapterCount = chapter.CompletedDeliveryCount;
                    result.chapterComplete = chapter.ChapterCompleted;
                    result.balance = jobs.CurrentCurrency;
                    result.failed = jobs.DeliveryFailureSequence - failuresAtStart;
                    if (jobs.HasActiveDelivery) ObserveJob();
                    else if (active != 0)
                    {
                        bool failed = result.failed > lastFailure;
                        if (!failed)
                        {
                            if (result.balance < balanceBefore + reward ||
                                (chapterBefore < result.stages && result.chapterCount <= chapterBefore))
                            { End("error", "Job disappeared without matching reward and chapter progress"); return; }
                            result.deliveries++;
                        }
                        Event($"Job {active} {(failed ? "failed" : "delivered")} balance {result.balance}");
                        active = 0;
                        if (options.mode == "delivery" || result.failed >= 3)
                        { End(failed ? "failed" : "passed", failed ? "Delivery failed" : "Delivery complete"); return; }
                        Phase("dispatch");
                    }
                    if (!jobs.HasActiveDelivery)
                    {
                        if (result.chapterComplete && options.mode == "chapter")
                        { End("passed", "Chapter complete"); return; }
                        var item = jobs.ShopCatalogue?.Find("flamecouch");
                        if (result.chapterComplete && item == null)
                        { End("error", "Missing Flame Couch catalogue entry"); return; }
                        if (result.chapterComplete && (purchased || result.balance >= item.Price)) ExitRegion(item);
                        else Dispatch();
                    }
                    if (finished) return;
                    Record();
                    if (result.seconds - progress > options.stall)
                        End("stalled", $"No new progress for {options.stall}s during {result.phase}");
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                    End("error", ex.Message);
                }
            }

            private void ObserveJob()
            {
                var job = jobs.Deliveries[0];
                Phase("delivery " + job.Status);
                if (job.Couch != null && jobs.ActiveDestination?.DropPosition != null)
                    Measure(Vector3.Distance(job.Couch.transform.position, jobs.ActiveDestination.DropPosition.position));
                if (options.profile == "afk")
                    bots[3].PlaytestDestination ??= bots[3].transform.position;
                if (options.profile == "distraction")
                    bots[2].PlaytestDestination = (int)(result.seconds / 10) % 2 == 0
                        ? dispatcher.transform.position : (Vector3?)null;
            }

            private void Approach(Vector3 point)
            {
                var bot = bots[0];
                bot.PlaytestDestination = point;
                var agent = bot.GetComponent<NavMeshAgent>();
                if (agent.isActiveAndEnabled && agent.isOnNavMesh && agent.hasPath && !agent.pathPending &&
                    agent.pathStatus == NavMeshPathStatus.PathComplete)
                    Measure(agent.remainingDistance);
            }

            private void Dispatch()
            {
                Phase("dispatch");
                if (dispatcher == null)
                    dispatcher = DeliveryNPC.ActiveNpcs.FirstOrDefault(n => n != null && n.Manager == jobs);
                if (dispatcher == null) return;
                Approach(dispatcher.transform.position);
                for (int i = 1; i < bots.Length; i++)
                {
                    if (options.profile == "afk" && i == 3) continue;
                    bots[i].PlaytestDestination = dispatcher.CouchSpawnPosition;
                }
                var health = bots[0].GetComponent<PlayerHealth>();
                if (!health.IsAlive || health.IsKnockedDown || health.IsReturningToRing ||
                    dispatcher.InteractionDistanceSquared(bots[0].transform.position) > dialogueRange * dialogueRange) return;
                // The same server transaction used after a player confirms a tier.
                int top = options.profile == "cautious" ? 0 : options.profile == "ambitious" ? 2 :
                    Math.Min(2, result.deliveries);
                if (result.failed > lastFailure) top = Math.Max(0, previousTier - 1);
                for (int tier = top; tier >= 0; tier--)
                {
                    if (!jobs.TryStartDeliveryServer(dispatcher, tier)) continue;
                    foreach (var bot in bots) bot.PlaytestDestination = null;
                    active = jobs.Deliveries[0].Id;
                    chapterBefore = chapter.CompletedDeliveryCount;
                    balanceBefore = jobs.CurrentCurrency;
                    reward = jobs.Deliveries[0].Reward;
                    previousTier = tier;
                    lastFailure = result.failed;
                    Event($"Job {active} tier {tier} destination {jobs.ActiveDestination?.DisplayName}");
                    ObserveJob();
                    return;
                }
            }

            private void ExitRegion(ShopItemDefinition item)
            {
                var player = scene.m_team[0];
                var carrier = player.GetComponent<PlayerCouchCarrier>();
                var connection = scene.m_network.ClientManager.Connection;
                if (!purchased)
                {
                    Phase("shop");
                    if (terminal == null)
                        terminal = FindObjectsByType<WeaponShopTerminal>(FindObjectsSortMode.None)
                            .FirstOrDefault(t => t.Category == item.Category);
                    if (terminal == null) { End("error", "No Flame Couch terminal"); return; }
                    Approach(terminal.InteractionPosition);
                    if (!terminal.IsInRange(player.transform.position)) return;
                    // The host spectator becomes the customer. Bot navigation requires an unowned object.
                    player.GiveOwnership(connection);
                    try
                    {
                        if (!jobs.TryBeginWeaponTerminalServer(terminal, carrier)) return;
                        purchased = jobs.TryPurchaseShopItemServer(carrier, item.ItemId, 1);
                        jobs.ReleaseDialogueLockServer(carrier);
                    }
                    finally { player.RemoveOwnership(); }
                    if (purchased) Event("Purchased Flame Couch");
                    return;
                }
                if (ride == null)
                    ride = FlameCouchController.ActiveCouches.FirstOrDefault(c => c != null &&
                        c.IsServerInitialized && c.Phase != FlameCouchRidePhase.Display);
                if (ride == null) { Phase("waiting for ride"); return; }
                result.ride = ride.Phase.ToString();
                Phase("ride " + result.ride);
                if (!seated && ride.Phase == FlameCouchRidePhase.Boarding)
                {
                    int seat = Enumerable.Range(0, 4).Where(i => ride.GetEntry(i) != null && ride.GetOccupant(i) == null)
                        .OrderBy(i => (ride.GetEntry(i).position - player.transform.position).sqrMagnitude)
                        .DefaultIfEmpty(-1).First();
                    if (seat < 0) return;
                    Vector3 entry = ride.GetEntry(seat).position;
                    Approach(entry);
                    if (Vector3.Distance(entry, player.transform.position) > ride.Settings.InteractionRange) return;
                    player.GiveOwnership(connection);
                    seated = ride.TrySitServer(player.GetComponent<PlayerTruckInteractor>(), seat);
                    if (!seated) player.RemoveOwnership();
                    else bots[0].PlaytestDestination = null;
                }
                if (!seated) return;
                Measure(ride.DistanceToRideEnd);
            }

            private void Record()
            {
                var s = new Sample { seconds = result.seconds, phase = result.phase, balance = jobs.CurrentCurrency };
                for (int i = 0; i < bots.Length; i++)
                {
                    s.positions[i] = bots[i].transform.position;
                    s.health[i] = bots[i].GetComponent<PlayerHealth>().CurrentHealth;
                    var agent = bots[i].GetComponent<NavMeshAgent>();
                    s.paths[i] = !agent.isActiveAndEnabled || !agent.isOnNavMesh ? "OffMesh" :
                        agent.pathPending ? "Pending" : agent.hasPath ? agent.pathStatus.ToString() : "Idle";
                    s.actions[i] = bots[i].PlaytestDestination.HasValue ? "Navigate" : bots[i].State.ToString();
                }
                if (jobs.HasActiveDelivery)
                {
                    var job = jobs.Deliveries[0];
                    s.id = job.Id;
                    s.tier = job.TierIndex;
                    s.status = job.Status.ToString();
                    s.remaining = jobs.GetRemainingTime(job);
                    s.destination = jobs.ActiveDestination?.DisplayName;
                    if (job.Couch != null && jobs.ActiveDestination?.DropPosition != null)
                    {
                        s.couch = job.Couch.transform.position;
                        s.target = jobs.ActiveDestination.DropPosition.position;
                        s.distance = Vector3.Distance(s.couch, s.target);
                    }
                }
                File.AppendAllText(Path.Combine(folder, "trace.jsonl"), JsonUtility.ToJson(s) + "\n");
                result.samples++;
                if (window) SuburbsPlaytest.Latest = s;
                if (options.capture && result.seconds >= nextCapture)
                {
                    nextCapture = result.seconds + 10;
                    ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"frame-{result.samples:D6}.png"));
                }
            }

            internal void Shutdown()
            {
                Application.logMessageReceived -= OnLog;
                if (window && !finished) End("stopped", "Play Mode ended before completion", false);
            }

            private void End(string outcome, string reason, bool exit = true)
            {
                finished = true;
                Application.logMessageReceived -= OnLog;
                result.outcome = outcome == "passed" && result.errors > 0 ? "error" : outcome;
                result.reason = firstError == null ? reason : reason + " | " + firstError;
                try
                {
                    File.WriteAllText(Path.Combine(folder, "result.json"), JsonUtility.ToJson(result, true));
                    if (window)
                    {
                        File.WriteAllText(Path.Combine(folder, "report.md"),
                            $"# Suburbs playtest — {result.outcome}\n\n{result.reason}\n\n" +
                            $"Seed {result.seed} · {result.profile} · {result.mode} · {result.seconds:F1} seconds\n\n" +
                            $"Delivered {result.deliveries} · Failed {result.failed} · Balance ${result.balance:N0}\n\n" +
                            $"Final phase — {result.phase}\n\nGameplay errors {result.errors} · Editor indexing errors {result.editorErrors}\n\n" +
                            "[Events](events.txt) · [Run details](result.json) · [Configuration](config.json)" +
                            (result.samples > 0 ? " · [Trace](trace.jsonl)" : ""));
                    }
                }
                finally
                {
                    if (exit && window) EditorApplication.ExitPlaymode();
                    else if (exit && Application.isBatchMode) EditorApplication.Exit(result.outcome == "passed" ? 0 : 2);
                }
            }
        }
    }
}
#endif
