"""Explicit serialized-asset authoring. Does not run inside Unity or on import.

Creates missing audio settings/voice assets and adds presentation components to
saved player/cargo/trolley prefabs. Existing settings and component tuning survive
subsequent runs. Run create_interaction_sounds.py first.
"""
import re
from pathlib import Path
from create_interaction_sounds import ROOT, PALETTE, LOOPS, guid


def meta(path, script=False, folder=False):
    target = Path(str(path) + ".meta")
    if target.exists():
        return re.search(r"guid: ([a-f0-9]+)", target.read_text()).group(1)
    ident = guid(str(path.relative_to(ROOT)).replace("\\", "/"))
    content = f"fileFormatVersion: 2\nguid: {ident}\n"
    if folder:
        content += "folderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n"
    elif script:
        content += "MonoImporter:\n  externalObjects: {}\n  serializedVersion: 2\n  defaultReferences: []\n  executionOrder: 0\n  icon: {instanceID: 0}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n"
    else:
        content += "NativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 11400000\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n"
    target.write_text(content)
    return ident


def main():
    for path in (ROOT / "Assets/_Project/Audio/Interactions", ROOT / "Assets/_Project/Resources/Audio"):
        path.mkdir(parents=True, exist_ok=True)
        meta(path, folder=True)
    scripts = [
        "Feedback/InteractionAudioSettings.cs", "Feedback/InteractionAudioVoice.cs",
        "Feedback/InteractionAudioPresenter.cs", "Gameplay/Weapons/PlayerWeaponController.InteractionAudio.cs",
        "Gameplay/Delivery/DeliveryManager.InteractionAudio.cs",
    ]
    ids = {Path(p).stem: meta(ROOT / "Assets/_Project/Scripts" / p, script=True) for p in scripts}
    voice = ROOT / "Assets/_Project/Prefabs/Feedback/InteractionAudioVoice.prefab"
    if not voice.exists():
        body = (ROOT / "Assets/_Project/Prefabs/Weapons/WeaponAudioVoice.prefab").read_text()
        body = body.replace("  m_Name: WeaponAudioVoice", "  m_Name: InteractionAudioVoice")
        body = body.replace("  - component: {fileID: 8200000}", "  - component: {fileID: 8200000}\n  - component: {fileID: 11400000}")
        body += f"""--- !u!114 &11400000
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: 100000}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {ids['InteractionAudioVoice']}, type: 3}}
  m_Name: 
  m_EditorClassIdentifier: Assembly-CSharp::CouchGuys.Feedback.InteractionAudioVoice
  m_source: {{fileID: 8200000}}
"""
        voice.write_text(body)
    voice_meta = Path(str(voice) + ".meta")
    if not voice_meta.exists():
        voice_meta.write_text(f"fileFormatVersion: 2\nguid: {guid('InteractionVoicePrefab')}\nPrefabImporter:\n  externalObjects: {{}}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n")
    voice_id = re.search(r"guid: ([a-f0-9]+)", voice_meta.read_text()).group(1)
    settings = ROOT / "Assets/_Project/Resources/Audio/InteractionAudioSettings.asset"
    if not settings.exists():
        body = f"""%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!114 &11400000
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: 0}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {ids['InteractionAudioSettings']}, type: 3}}
  m_Name: InteractionAudioSettings
  m_EditorClassIdentifier: Assembly-CSharp::CouchGuys.Feedback.InteractionAudioSettings
  VoicePrefab: {{fileID: 11400000, guid: {voice_id}, type: 3}}
  MasterVolume: 0.8
  MaximumVoices: 40
  FadeSeconds: 0.09
  Cues:
"""
        for index, spec in enumerate(PALETTE[:39]):
            name = spec[0]
            volume = .24 if name in LOOPS else .5
            if name == "Hit": volume = .18
            if name == "Elimination": volume = .32
            body += f"""  - Id: {index}
    Clip: {{fileID: 8300000, guid: {guid(name)}, type: 3}}
    Volume: {volume}
    PitchVariation: {0 if name in LOOPS or index == 38 else .04}
    MinimumDistance: 1.5
    MaximumDistance: 22
"""
        settings.write_text(body)
    meta(settings)
    # Assign only empty use-audio fields; never replace an Inspector customization.
    for item, cue in [("EmergencyDuctTape", "UseTape"), ("ProbablyFineRepairSpray", "UseSpray"), ("PremiumRobotOil", "UseOil")]:
        path = ROOT / f"Assets/_Project/Settings/Healing/{item}.asset"
        body = path.read_text()
        body = body.replace("m_useAudio: {fileID: 0}", f"m_useAudio: {{fileID: 8300000, guid: {guid(cue)}, type: 3}}")
        path.write_text(body)
    # Work on existing serialized objects, preserving all file IDs and references.
    component_ids = ["d7c9826403ae43f99d1e670c3843911a", "7b3a20165b93403896f0d7855b3ec949", "f5ef7d8369d6433bb98ea2b25d07e70c"]
    count = 0
    for path in (ROOT / "Assets/_Project/Prefabs").rglob("*.prefab"):
        body = path.read_text(encoding="utf-8-sig")
        if ids['InteractionAudioPresenter'] in body:
            continue
        objects = set()
        for block in re.split(r"(?=^--- !u!)", body, flags=re.M):
            if not block.startswith("--- !u!114 ") or not any(f"guid: {g}," in block for g in component_ids):
                continue
            obj = re.search(r"m_GameObject: \{fileID: (\d+)\}", block)
            if obj: objects.add(obj.group(1))
        for obj in objects:
            object_pattern = rf"(^--- !u!1 &{obj}\nGameObject:\n.*?)(  m_Layer:)"
            if not re.search(object_pattern, body, flags=re.M | re.S):
                continue  # Inherited objects get the presentation component from their base.
            new_id = 8820100000000000000 + int(obj) % 1000000
            while f"&{new_id}\n" in body: new_id += 1
            body = re.sub(object_pattern, lambda m: m[1] + f"  - component: {{fileID: {new_id}}}\n" + m[2], body, count=1, flags=re.M | re.S)
            body += f"""--- !u!114 &{new_id}
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {obj}}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {ids['InteractionAudioPresenter']}, type: 3}}
  m_Name: 
  m_EditorClassIdentifier: Assembly-CSharp::CouchGuys.Feedback.InteractionAudioPresenter
  m_volume: 1
  m_movementThreshold: 0.4
  m_impactCooldown: 0.25
"""
            count += 1
        if objects:
            path.write_text(body, encoding="utf-8")
    print(f"Saved settings, voice prefab, healing references and {count} prefab presentation components.")


if __name__ == "__main__":
    main()
