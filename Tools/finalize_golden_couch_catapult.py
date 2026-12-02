"""Add missing stable metadata without replacing validated import settings."""
from pathlib import Path
import uuid
ROOT=Path(__file__).resolve().parents[1]
OUT=ROOT/'Assets/_Project/Models/GoldenCouchCatapult'
def guid(p):return uuid.uuid5(uuid.NAMESPACE_URL,'couchguys/golden-catapult/asset/'+p.relative_to(ROOT).as_posix()).hex
for p in [OUT,*sorted(OUT.rglob('*'))]:
    if p.suffix=='.meta':continue
    meta=Path(str(p)+'.meta')
    if meta.exists():continue
    head='fileFormatVersion: 2\nguid: '+guid(p)+'\n'
    if p.is_dir():body='folderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n'
    elif p.suffix=='.png':body='TextureImporter:\n  serializedVersion: 13\n  externalObjects: {}\n  mipmaps:\n    enableMipMap: 0\n    sRGBTexture: 1\n  isReadable: 0\n  textureType: 0\n  textureShape: 1\n  maxTextureSize: 2048\n  textureSettings:\n    serializedVersion: 2\n    filterMode: 1\n    aniso: 1\n    mipBias: 0\n    wrapU: 1\n    wrapV: 1\n    wrapW: 1\n  spriteMode: 0\n  alphaIsTransparency: 0\n  userData: Review render only\n  assetBundleName: \n  assetBundleVariant: \n'
    else:body='TextScriptImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n'
    meta.write_text(head+body)
print('Preserved existing material and model GUIDs; completed asset metadata.')
