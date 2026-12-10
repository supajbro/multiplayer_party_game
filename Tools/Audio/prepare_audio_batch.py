"""Prepare an isolated, minimal Unity project for the real audio service's tests."""
import shutil
from pathlib import Path
from create_interaction_sounds import ROOT

target = ROOT / "artifacts/audio/BatchProject"
target.mkdir(parents=True, exist_ok=True)

def copy(relative):
    src = ROOT / relative
    dst = target / relative
    dst.parent.mkdir(parents=True, exist_ok=True)
    if src.is_dir(): shutil.copytree(src, dst, dirs_exist_ok=True)
    else: shutil.copy2(src, dst)

for name in ("InteractionAudioVoice", "InteractionAudioSettings"):
    copy(f"Assets/_Project/Scripts/Feedback/{name}.cs")
    copy(f"Assets/_Project/Scripts/Feedback/{name}.cs.meta")
for path in ("Assets/_Project/Audio/Interactions", "Assets/_Project/Resources/Audio",
             "Assets/_Project/Prefabs/Feedback/InteractionAudioVoice.prefab",
             "Assets/_Project/Prefabs/Feedback/InteractionAudioVoice.prefab.meta",
             "ProjectSettings/ProjectVersion.txt"):
    copy(path)
(target / "Assets/Editor").mkdir(parents=True, exist_ok=True)
shutil.copy2(ROOT / "Tools/Unity/ValidateInteractionAudio.cs", target / "Assets/Editor/ValidateInteractionAudio.cs")
(target / "Packages").mkdir(exist_ok=True)
(target / "Packages/manifest.json").write_text('{"dependencies": {"com.unity.modules.audio": "1.0.0"}}')
print(target)
