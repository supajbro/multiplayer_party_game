"""Install only new authored assets, preserving every staged source asset."""
from pathlib import Path
import hashlib, json, re, shutil, uuid

root = Path(__file__).resolve().parents[1]
stage = root / '.utmp/baseballbat-robot-unity'
for relative, expected in json.loads((stage/'source-hashes.json').read_text()).items():
    assert hashlib.sha256((root/relative).read_bytes()).hexdigest() == expected, f'Source changed: {relative}'
paths = [
    'Assets/_Project/Prefabs/Enemies/BaseballBat_Robot.prefab',
    'Assets/_Project/Materials/Enemies/BaseballBat_Robot',
    'Assets/_Project/Animations/Enemies/BaseballBat_Robot',
    'Assets/_Project/Models/Enemies/BaseballBat_Robot',
]
def folder_meta(folder):
    if folder == root/'Assets' or not folder.is_relative_to(root/'Assets'): return
    folder_meta(folder.parent)
    meta = Path(str(folder)+'.meta')
    if not meta.exists():
        meta.write_text(f'fileFormatVersion: 2\nguid: {uuid.uuid4().hex}\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {{}}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n')
count = 0
for relative in paths:
    src = stage/relative
    assert src.exists(), src
    files = [src, Path(str(src)+'.meta')] if src.is_file() else [Path(str(src)+'.meta')] + list(src.rglob('*'))
    for path in files:
        if not path.is_file(): continue
        dst = root/path.relative_to(stage)
        assert not dst.exists(), f'Refusing to overwrite existing asset: {dst}'
        dst.parent.mkdir(parents=True, exist_ok=True)
        folder_meta(dst.parent)
        shutil.copy2(path,dst)
        count += 1
review = root/'Artifacts/BaseballBat_Robot'
report = review/'Validation.txt'
report.write_text(report.read_text()+f'PASS SHA256 unchanged for all {len(json.loads((stage/"source-hashes.json").read_text()))} source assets, including player prefab, original robot model, original materials and bat\n')
print(f'Installed {count} new files. Player/model/shared materials verified unchanged.')
