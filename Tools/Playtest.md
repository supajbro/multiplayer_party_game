# Couch Guys Suburbs playtester

## Watch a test in Unity

Open **Tools → Couch Guys → Playtester** in Edit Mode. Dock it beside the Game view. Choose **Delivery** for one job, **Chapter** for the seven stages, or **Region** for the summit attempt. Choose the profile and seed, then click **Start test**. The window uses the existing AITest scene as a temporary Play Mode start scene. It restores the previous selection on return to Edit Mode.

Use **Follow** and **Distance** to change the Game view camera. Couch follows the team until a delivery couch is present. **Pause** suspends the trial clock. **Stop test** ends Play Mode and retains partial results. **Show latest results** reveals the attempt folder. Closing the tab leaves the test running. Reopen the window or use Unity's Play button to stop it.

The window runs one test directly in Play Mode without PowerShell. Use the launcher below for unattended sweeps and retries.

## Run in a separate batch project

Use PowerShell 7 on Windows from the project root. Unity Hub's installed editor version is read from ProjectVersion.txt. Supply -Unity with a different executable path if needed. The launcher uses a separate batch project in Temp/PlaytesterProject and does not drive the interactive editor. Keep the local FishNet test port free. Allow several minutes for first import.

```powershell
# Quick check
./Tools/Playtest.ps1 -Mode delivery -Seed 12345

# Chapter progression, followed by earning the Flame Couch and attempting the summit
./Tools/Playtest.ps1 -Mode region -Seed 12345

# Seed sweep with one repeat of each unsuccessful run
./Tools/Playtest.ps1 -Mode chapter -Seed 500 -Runs 12 -Profile rotate -Retries 1

# Save periodic Game view images using a graphics-capable batch session
./Tools/Playtest.ps1 -Mode delivery -Seed 12345 -Capture
```

Each attempt starts a fresh Unity process with the saved AITest scene, a FishNet host, one local observer and four existing AI teammates. The first bot goes to the dispatcher. Jobs use the AI server purchase path, including its destination and price checks. The AI uses its normal navigation, combat, carrying, revival and built-in recovery behaviour. The harness does not grant money, teleport cargo or force a delivery result. This exercises server gameplay. It does not test human input, dialogue UI or independent remote players.

| Mode | Stop condition |
| --- | --- |
| delivery | One job resolved |
| chapter | Server marks the chapter complete |
| region (default) | Chapter complete, then a paid Flame Couch ride reaches Arrived or starts the Water transfer |

The chapter manager advances on successful jobs. The runner does not enforce extra tier or van requirements. It continues doing deliveries after the chapter if it needs additional funds. For the shop transaction and boarding only, the first bot takes ownership through the host connection. The other three bots are unowned helpers. The finish line is the end of Suburbs, before validating Water gameplay.

Balanced tries easy, medium, then hard as the team earns money. It tries cheaper tiers if dispatch fails. Cautious sticks to easy. Ambitious tries hard first. AFK keeps one teammate at a fixed point during deliveries. Distraction redirects one teammate to the dispatcher every other ten seconds. Rotate cycles through the five profiles across seeds. A replay repeats settings and seed. Physics and AI decisions can vary.

## Reading results

Open Logs/Playtester/<timestamp>/report.md. Each attempt has a folder named <seed>-<attempt> with config.json, unity.log, events.txt, trace.jsonl and result.json as far as startup allowed. Trace rows include positions, health, behaviour, job, time remaining and distance to the drop. Screenshots are optional at ten-second intervals. Run the report independently after an interrupted sweep with `./Tools/PlaytestReport.ps1 -Folder <path>`.

- The default wall time limit is 3600 seconds per attempt, including world generation but excluding editor launch. Change it with -Timeout. Three failed jobs end a chapter or region run.
- -Stall defaults to 90 seconds without a new phase or a metre of improvement. Detours, combat and navigation failures can all cause a stall. Inspect the trace before calling it a level bug.
- The summary separates a known Unity Editor SearchDatabase indexing exception from game errors. Frame timings describe the editor batch session, not a player build.
- Exit 0 means every attempt passed. Exit 2 means at least one unsuccessful gameplay attempt, even if a repeat passed. A launcher failure stops the sweep.
- Staging copies new and changed files. If assets have been deleted or renamed since a previous run, use a fresh test copy. The test project is disposable. Results stay under Logs.

