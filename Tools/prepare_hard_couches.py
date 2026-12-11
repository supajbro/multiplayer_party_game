"""Prepare import metadata for explicitly authored Hard meshes; no Editor automation."""
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
source=(ROOT/'Tools/prepare_medium_couches_assets.py').read_text()
source=source.replace('/Couch/Medium','/Couch/Hard').replace('MC_','HC_')
exec(compile(source,__file__,'exec'))
