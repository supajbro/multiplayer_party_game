# Performance recording

In gameplay, open **F2 > Performance > Start performance recording**. Close the menu and reproduce the problem. Press **F3** to annotate a hitch without opening the menu, or enter a note in the Performance tab. Select **Stop and save report**, then **Open recordings folder**. Recording continues until stopped by default. Set a positive duration, frame count or output size to enable the corresponding limit. Zero disables it. Settings are serialized on `Assets/_Project/Prefabs/Players/Player.prefab`'s `GamePerformanceRecorder`.

Each unique directory under `Application.persistentDataPath/PerformanceRecordings` has a sibling ZIP. Share that ZIP with the matching project checkout. No upload occurs. The original files remain readable without extracting the ZIP.

| File | Purpose |
| --- | --- |
| `READ_ME_FIRST.txt` | Definitions, units, caveats, instrumented source methods and an agent investigation workflow |
| `session.json` | Hardware, build identity, Git revision/script fingerprint when available, quality/frame cap settings, counter availability and recording limits |
| `summary.txt` | FPS, nearest-rank frame-time percentiles, hitch counts, data coverage/drops, worst 20 frames and their measured system costs |
| `frames.csv` | Every accepted frame: monotonic frame intervals, available CPU/GPU/render/memory/GC counters and observed context flags |
| `samples.csv` | Compact one-second overview |
| `systems.csv` | Inclusive per-frame local AI, delivery Update/FixedUpdate and teammate-spawn timings/call counts |
| `hitches.csv` | Frame rows exceeding the configured hitch threshold |
| `events.jsonl` | Timestamped annotations, structured context, scene/delivery changes and bounded main-thread warnings/errors with stack traces |

Blank numeric cells mean unavailable. GPU results may lag CPU frames. Timings are inclusive and selective; do not add overlapping scopes or interpret thread waits as CPU execution. Host recordings measure the host, and client recordings measure that client. See the included instructions before diagnosing causes. The recorder measures its own main-thread Update cost, but background I/O, compression, initialization and profiling counters also add overhead. Use equivalent runs with recording off to quantify total impact. No Deep Profiling or binary profiler capture is enabled.

The build processor adds `CouchGuysPerformanceBuild.json` to build output using `BuildPlayerContext.AddAdditionalPathToStreamingAssets`. It writes only a temporary metadata file, without changing source assets or prefabs. This stamp contains Git HEAD, tracked-change status and a fingerprint of all project script bytes; it does not archive source code or fingerprint all assets/packages. The optional Inspector source revision can label builds manually. StreamingAssets must be accessible as files for the runtime stamp reader; otherwise identity remains explicitly unknown.

The writer uses a bounded queue and a background task. It drops and reports data rather than blocking gameplay if the queue saturates. Limits are checked at batch boundaries; a final batch can exceed the byte threshold, and keeping originals plus a ZIP takes additional disk space. CSV buffers flush periodically. An abrupt process kill may lose the latest buffers; missing `summary.txt` or the presence of `INCOMPLETE.txt` identifies an unfinished/failed export. Graceful application exit waits up to two seconds for the writer.

## Validation

`Tools/Performance/PerformanceReportSmokeTests.cs` is a standalone .NET harness that links the actual writer and workload accumulator. It tests percentile calculations, hitch thresholds, CSV locale, JSONL escaping, ZIP contents, unavailable values, queue saturation, output limits, export failures, immediate stop and correct separation of Update/FixedUpdate frames. It requires no Unity license; a temporary SDK project should include those three source files and target .NET 8 or newer.

Run the Unity integration probe with `Tools/run-performance-recording-validation.ps1` (optional `-Python` interpreter path and `-Unity` executable path). It stages current runtime scripts and saved bootstrap dependencies in an isolated project, then runs Unity in graphics-enabled batch mode. It checks ownership restrictions, pause, menu closure, notes/warnings, repeated recording, exports and disable cleanup. It does not modify source assets or connect to a live Steam session. Evidence is copied to `Artifacts/UIReview/PerformanceRecording`.

Actual rendered UI screenshots and the required visual iteration passes are a separate gate. A batch capture producing no image is a blocked visual check, even when runtime validation passes.
