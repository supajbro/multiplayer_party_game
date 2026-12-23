using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;
using static CouchGuys.Testing.AITestController;

namespace CouchGuys.Testing
{
    [InitializeOnLoad]
    internal static class WindowTrial
    {
        const string Previous = SuburbsPlaytest.WindowKey + ".Previous";
        const string Last = SuburbsPlaytest.WindowKey + ".Last";
        internal static string Folder => SessionState.GetString(Last, "");
        internal static bool Active => SessionState.GetString(SuburbsPlaytest.WindowKey, "") != "";

        static WindowTrial()
        {
            EditorApplication.playModeStateChanged += Changed;
            EditorApplication.delayCall += () =>
            {
                if (Active && !EditorApplication.isPlayingOrWillChangePlaymode) Finish();
            };
        }

        internal static void Start(Options options)
        {
            if (Active || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
            var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/AITest.unity");
            if (!scene) throw new FileNotFoundException("Missing Assets/Scenes/AITest.unity");
            var folder = Path.GetFullPath(Path.Combine("Logs", "Playtester",
                DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"), options.seed + "-0"));
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, "config.json");
            File.WriteAllText(path, JsonUtility.ToJson(options, true));
            SessionState.SetString(Last, folder);
            SessionState.SetString(Previous, AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene) ?? "");
            SessionState.SetString(SuburbsPlaytest.WindowKey, path);
            SessionState.SetString(SuburbsPlaytest.Key, path);
            SuburbsPlaytest.ResetMonitor();
            try
            {
                EditorSceneManager.playModeStartScene = scene;
                EditorApplication.EnterPlaymode();
            }
            catch { Finish(); throw; }
        }

        static void Changed(PlayModeStateChange change)
        {
            if (!Active) return;
            if (change == PlayModeStateChange.EnteredEditMode) Finish();
            if (change == PlayModeStateChange.EnteredPlayMode)
            {
                EditorApplication.delayCall += () =>
                {
                    if (Active && EditorApplication.isPlaying && SuburbsPlaytest.Live == null)
                    {
                        Debug.LogError("Playtester could not start the AITest scene.");
                        EditorApplication.ExitPlaymode();
                    }
                };
            }
        }

        static void Finish()
        {
            string previous = SessionState.GetString(Previous, "");
            EditorSceneManager.playModeStartScene = previous.Length == 0 ? null :
                AssetDatabase.LoadAssetAtPath<SceneAsset>(previous);
            SessionState.EraseString(Previous);
            SessionState.EraseString(SuburbsPlaytest.WindowKey);
            SessionState.EraseString(SuburbsPlaytest.Key);
            SuburbsPlaytest.ResetMonitor();
        }

        internal static Result ReadLast()
        {
            if (Folder.Length == 0) return null;
            string path = Path.Combine(Folder, "result.json");
            if (File.Exists(path)) return JsonUtility.FromJson<Result>(File.ReadAllText(path));
            return new Result { outcome = "interrupted", reason = "No final result. Check the Unity Console." };
        }
    }

    public sealed class PlaytesterWindow : EditorWindow
    {
        enum Goal { Delivery, Chapter, Region }
        enum Behaviour { Balanced, Cautious, Ambitious, AFK, Distraction }
        enum Target { Couch, Team, Bot1, Bot2, Bot3, Bot4 }
        [SerializeField] Goal goal = Goal.Region;
        [SerializeField] Behaviour profile;
        [SerializeField] Target target;
        [SerializeField] int seed = 12345, timeout = 3600, stall = 90;
        [SerializeField] float zoom = 1;
        [SerializeField] bool capture;
        VisualElement settings;
        Button start, stop, pause, files;
        Label status, stats, job, note;
        readonly VisualElement[] crew = new VisualElement[4];
        readonly Label[] health = new Label[4], activity = new Label[4];
        Result last;
        bool wasActive;

        [MenuItem("Tools/Couch Guys/Playtester")]
        public static void Open()
        {
            var window = GetWindow<PlaytesterWindow>();
            window.titleContent = new GUIContent("Playtester");
            window.minSize = new Vector2(330, 400);
            window.Show();
        }

        static Color Tint(string hex) => ColorUtility.TryParseHtmlString(hex, out var color) ? color : Color.white;

        static VisualElement Row(VisualElement parent)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.marginTop = 5;
            parent.Add(row);
            return row;
        }

        static Label Text(VisualElement parent, string value, int size = 12, string color = null)
        {
            var label = new Label(value);
            label.style.fontSize = size;
            label.style.whiteSpace = WhiteSpace.Normal;
            label.style.marginTop = 4;
            if (color != null) label.style.color = Tint(color);
            parent.Add(label);
            return label;
        }

        static Button ActionButton(VisualElement parent, string label, Action click)
        {
            var b = new Button(click) { text = label };
            b.style.backgroundImage = StyleKeyword.None;
            b.style.backgroundColor = Tint("#32475C");
            b.style.color = Color.white;
            b.style.borderTopLeftRadius = b.style.borderTopRightRadius =
                b.style.borderBottomLeftRadius = b.style.borderBottomRightRadius = 5;
            b.RegisterCallback<PointerEnterEvent>(_ => b.style.opacity = .82f);
            b.RegisterCallback<PointerLeaveEvent>(_ => b.style.opacity = 1f);
            b.style.flexGrow = 1;
            b.style.height = 27;
            parent.Add(b);
            return b;
        }

        static void Field<T>(VisualElement parent, BaseField<T> field, T value, Action<T> assign)
        {
            field.SetValueWithoutNotify(value);
            field.labelElement.style.minWidth = 115;
            field.labelElement.style.width = 115;
            field.style.marginTop = 4;
            if (field is IntegerField || field is EnumField)
            {
                var input = field.Q(className: "unity-base-field__input");
                if (input != null)
                {
                    input.style.backgroundColor = Tint("#23394C");
                    input.style.color = Color.white;
                    input.style.minHeight = 20;
                }
            }
            field.RegisterValueChangedCallback(e => assign(e.newValue));
            parent.Add(field);
        }

        public void CreateGUI()
        {
            rootVisualElement.Clear();
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            rootVisualElement.Add(scroll);
            scroll.style.flexGrow = 1;
            var body = scroll.contentContainer;
            body.style.paddingLeft = body.style.paddingRight = 10;
            body.style.paddingTop = body.style.paddingBottom = 10;
            var panel = new VisualElement();
            body.Add(panel);
            panel.style.backgroundColor = Tint("#112438");
            panel.style.paddingLeft = panel.style.paddingRight = 12;
            panel.style.paddingTop = 7;
            panel.style.paddingBottom = 12;
            panel.style.borderTopLeftRadius = panel.style.borderTopRightRadius =
                panel.style.borderBottomLeftRadius = panel.style.borderBottomRightRadius = 9;
            Text(panel, "COUCH GUYS    /    SUBURBS", 11, "#70E6FC").style.unityFontStyleAndWeight = FontStyle.Bold;
            status = Text(panel, "", 19, "#FFF0D4");
            status.style.unityFontStyleAndWeight = FontStyle.Bold;
            stats = Text(panel, "", 13, "#FFFFFF");
            job = Text(panel, "", 12, "#BAD0E2");
            for (int i = 0; i < crew.Length; i++)
            {
                var row = crew[i] = Row(panel);
                Text(row, $"Bot {i+1}", 12, "#BAD0E2").style.width = 46;
                health[i] = Text(row, "");
                health[i].style.width = 64;
                activity[i] = Text(row, "", 12, "#FFFFFF");
                activity[i].style.flexShrink = 1;
            }

            var controls = Row(body);
            start = ActionButton(controls, "Start test", Begin);
            start.style.backgroundColor = Tint("#FFC15C");
            start.style.color = Tint("#132736");
            start.style.unityFontStyleAndWeight = FontStyle.Bold;
            pause = ActionButton(controls, "Pause", () => EditorApplication.isPaused = !EditorApplication.isPaused);
            stop = ActionButton(controls, "Stop test", () => { if (WindowTrial.Active) EditorApplication.ExitPlaymode(); });

            settings = new VisualElement();
            body.Add(settings);
            Text(settings, "Test settings", 13).style.unityFontStyleAndWeight = FontStyle.Bold;
            Field<Enum>(settings, new EnumField("Goal", goal), goal, v => goal = (Goal)v);
            Field<Enum>(settings, new EnumField("Bot profile", profile), profile, v => profile = (Behaviour)v);
            var seedRow = Row(settings);
            var number = new IntegerField("World seed");
            number.style.flexGrow = 1;
            Field(seedRow, number, seed, v => seed = v);
            ActionButton(seedRow, "Random", () => number.value = Guid.NewGuid().GetHashCode() & int.MaxValue);
            Field(settings, new IntegerField("Time limit (s)"), timeout, v => timeout = v);
            Field(settings, new IntegerField("Stall limit (s)"), stall, v => stall = v);
            Field(settings, new Toggle("Screenshots"), capture, v => capture = v);
            note = Text(body, "");
            Text(body, "Spectator  /  Game view", 13).style.unityFontStyleAndWeight = FontStyle.Bold;
            Field<Enum>(body, new EnumField("Follow", target), target, v => { target = (Target)v; CameraSettings(); });
            Field(body, new Slider("Distance", .45f, 2.5f), zoom, v => { zoom = v; CameraSettings(); });
            CameraSettings();
            files = ActionButton(Row(body), "Show latest results", () => EditorUtility.RevealInFinder(WindowTrial.Folder));
            wasActive = WindowTrial.Active;
            if (!wasActive) last = WindowTrial.ReadLast();
            Refresh();
            body.schedule.Execute(Refresh).Every(250);
        }

        void CameraSettings()
        {
            SuburbsPlaytest.Follow = (int)target;
            SuburbsPlaytest.Zoom = zoom;
        }

        void Begin()
        {
            CameraSettings();
            WindowTrial.Start(new Options { mode = goal.ToString().ToLowerInvariant(),
                profile = profile.ToString().ToLowerInvariant(), seed = seed, timeout = timeout,
                stall = stall, capture = capture });
            Refresh();
        }

        void Refresh()
        {
            bool active = WindowTrial.Active;
            if (!active && wasActive) last = WindowTrial.ReadLast();
            wasActive = active;
            bool busy = EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling;
            bool valid = timeout >= 10 && stall >= 5 && stall <= timeout;
            settings.style.display = active ? DisplayStyle.None : DisplayStyle.Flex;
            start.style.display = active ? DisplayStyle.None : DisplayStyle.Flex;
            start.SetEnabled(!busy && valid);
            pause.style.display = stop.style.display = active ? DisplayStyle.Flex : DisplayStyle.None;
            pause.SetEnabled(active && EditorApplication.isPlaying);
            pause.text = EditorApplication.isPaused ? "Resume" : "Pause";
            stop.SetEnabled(active && EditorApplication.isPlaying);
            files.SetEnabled(Directory.Exists(WindowTrial.Folder));
            note.style.display = active ? DisplayStyle.None : DisplayStyle.Flex;
            note.text = busy ? "Wait for Edit Mode to start a test." :
                !valid ? "Use at least 10 seconds total and a stall limit between 5 and the time limit." :
                goal == Goal.Region ? "Complete the chapter, buy the Flame Couch and reach the summit." :
                goal == Goal.Chapter ? "Complete all Suburbs chapter stages." : "Finish one delivery.";
            DrawStatus(active ? SuburbsPlaytest.Live : last, active ? SuburbsPlaytest.Latest : null, active);
        }

        internal void DrawStatus(Result r, Sample s, bool active)
        {
            string phase = r?.phase switch
            {
                "delivery CouchSpawned" => "Couch on conveyor",
                "delivery Accepted" => "Delivery accepted",
                "delivery Transport" => "Delivery in progress",
                "dispatch" => "Returning to dispatch",
                "startup" => "Generating Suburbs",
                null => "Starting…",
                _ => ObjectNames.NicifyVariableName(r.phase)
            };
            status.text = active ? EditorApplication.isPaused ? "Paused" : phase :
                r == null ? "Ready to test" : $"Last run  /  {ObjectNames.NicifyVariableName(r.outcome)}";
            stats.text = r == null ? "4 teammates   ·   Local host" :
                $"{(int)r.seconds / 60:00}:{(int)r.seconds % 60:00}   ·   {r.deliveries} delivered   ·   {r.failed} failed   ·   ${r.balance:N0}";
            job.text = r == null ? "Choose a goal and seed below." :
                !active ? $"Seed {r.seed}   ·   {r.reason}" :
                s == null ? $"Generating seed {r.seed}" :
                $"{r.chapterCount}/{r.stages} stages complete   ·   Seed {r.actualSeed}" +
                (s.id > 0 ? $"\n{s.destination}   ·   {s.remaining:F0}s left" + (s.distance >= 0 ? $"   ·   {s.distance:F0} m" : "") : "");
            for (int i = 0; i < crew.Length; i++)
            {
                crew[i].style.display = s == null ? DisplayStyle.None : DisplayStyle.Flex;
                if (s == null) continue;
                health[i].text = $"{s.health[i]:F0} HP";
                health[i].style.color = Tint(s.health[i] <= 25 ? "#FFC15C" : "#A0F2EE");
                activity[i].text = ObjectNames.NicifyVariableName(s.actions[i]);
            }
        }
    }
}
