"""Synchronize current menu inputs into the existing ignored batch project."""
import hashlib
from pathlib import Path
import shutil

root=Path(__file__).resolve().parent.parent
stage=root/".utmp/depot-menu-unity"
if not (stage/"Library").is_dir():
    raise SystemExit("Prepare the isolated depot-menu batch project first.")
for folder in ("Assets/_Project/Prefabs/UI/DepotMenu","Assets/_Project/Art/UI","Assets/_Project/Art/Fonts","Assets/_Project/UI","Assets/_Project/Scripts/UI"):
    for source in (root/folder).rglob("*"):
        if source.is_file():
            dest=stage/source.relative_to(root)
            if not dest.exists() or hashlib.sha256(source.read_bytes()).digest()!=hashlib.sha256(dest.read_bytes()).digest():
                dest.parent.mkdir(parents=True,exist_ok=True)
                shutil.copy2(source,dest)
for rel in ("Assets/Scenes/MainMenu.unity","Assets/Scenes/MainMenu.unity.meta","Assets/_Project/Resources/PlayerCharacters.asset","Assets/_Project/Resources/PlayerCharacters.asset.meta"):
    shutil.copy2(root/rel,stage/rel)
for name in ("RefineMainMenuPass5","ReviewMainMenuPass5"):
    source=root/"Tools/Unity"/(name+".cs")
    if source.exists():
        shutil.copy2(source,stage/"Assets/Editor"/source.name)
print("Menu capture project synchronized from current saved project inputs.")
