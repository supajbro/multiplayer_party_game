"""Offline integrity/audio checks and full-game Roslyn compilation response file."""
import array
import json
import math
import re
import wave
import xml.etree.ElementTree as ET
from pathlib import Path
from create_interaction_sounds import ROOT, OUT, PALETTE, LOOPS


def main():
    report = []
    for spec in PALETTE:
        path = OUT / (spec[0] + ".wav")
        with wave.open(str(path)) as f:
            assert f.getnchannels() == 1 and f.getsampwidth() == 2 and f.getframerate() == 44100, path
            samples = array.array("h", f.readframes(f.getnframes()))
        peak = max(abs(v) for v in samples) / 32768
        rms = math.sqrt(sum(v * v for v in samples) / len(samples)) / 32768
        assert .1 < peak < .9 and rms > .01, (path, peak, rms)
        if spec[0] in LOOPS:
            assert abs(samples[0] - samples[-1]) < 4000, (path, "loop seam")
        report.append({"cue": spec[0], "seconds": round(len(samples) / 44100, 3), "peak": round(peak, 3), "rms": round(rms, 3)})

    settings = (ROOT / "Assets/_Project/Resources/Audio/InteractionAudioSettings.asset").read_text()
    assert len(re.findall(r"^  - Id:", settings, re.M)) == 39
    # Check new references against the actual local GUID/file-ID pairs, including the voice's MonoBehaviour.
    guid_paths = {}
    for base in [OUT, ROOT / "Assets/_Project/Scripts/Feedback", ROOT / "Assets/_Project/Prefabs/Feedback"]:
        for meta in base.glob("*.meta"):
            match = re.search(r"guid: (\w+)", meta.read_text())
            if match: guid_paths[match[1]] = Path(str(meta)[:-5])
    for file_id, ident in re.findall(r"fileID: (\d+), guid: (\w+)", settings):
        assert ident in guid_paths and guid_paths[ident].exists(), ident
        if file_id not in ("8300000", "11500000"): assert f"&{file_id}\n" in guid_paths[ident].read_text(), ident
    presenter_meta = (ROOT / "Assets/_Project/Scripts/Feedback/InteractionAudioPresenter.cs.meta").read_text()
    presenter_id = re.search(r"guid: (\w+)", presenter_meta)[1]
    count = 0
    for prefab in (ROOT / "Assets/_Project/Prefabs").rglob("*.prefab"):
        body = prefab.read_text(encoding="utf-8-sig")
        if presenter_id not in body: continue
        anchors = re.findall(r"^--- !u!\d+ &(\d+)", body, re.M)
        assert len(anchors) == len(set(anchors)), (prefab, "duplicate file IDs")
        for block in re.split(r"(?=^--- !u!)", body, flags=re.M):
            if presenter_id not in block: continue
            ident = re.search(r"^--- !u!114 &(\d+)", block, re.M)[1]
            obj = re.search(r"m_GameObject: \{fileID: (\d+)\}", block)[1]
            game_object = re.search(rf"^--- !u!1 &{obj}\n(.*?)(?=^--- !u!|\Z)", body, re.M | re.S)[1]
            assert f"component: {{fileID: {ident}}}" in game_object, prefab
            count += 1

    # Use Unity's own compiler with the project's exact source list and managed references.
    project = ET.parse(ROOT / "Assembly-CSharp.csproj").getroot()
    def nodes(name): return project.findall(".//{*}" + name)
    sources = {str((ROOT / n.attrib["Include"]).resolve()) for n in nodes("Compile")}
    sources.update(str(p.resolve()) for p in (ROOT / "Assets/_Project/Scripts").rglob("*.cs") if "Editor" not in p.parts)
    references = {n.text for n in nodes("HintPath") if n.text and Path(n.text).exists()}
    references.update(str(p.resolve()) for p in (ROOT / "Library/ScriptAssemblies").glob("*.dll")
                      if not p.name.startswith("Assembly-CSharp"))
    defines = nodes("DefineConstants")[0].text
    lines = ["/noconfig", "/nostdlib+", "/target:library", "/langversion:latest", "/warn:4",
             '/out:"' + str(ROOT / "artifacts/audio/Assembly-CSharp.AudioValidation.dll") + '"', "/define:" + defines]
    lines.extend('/reference:"' + p + '"' for p in sorted(references))
    lines.extend('"' + p + '"' for p in sorted(sources))
    (ROOT / "artifacts/audio/compile.rsp").write_text("\n".join(lines))
    (ROOT / "artifacts/audio/AudioIntegrity.json").write_text(json.dumps({"clips": report, "prefabComponents": count}, indent=2))
    print(f"PASS: {len(report)} WAVs; 39 configured cues; {count} serialized prefab components; references and loop seams valid.")
    print(f"Prepared full compilation: {len(sources)} sources, {len(references)} references.")


if __name__ == "__main__":
    main()
