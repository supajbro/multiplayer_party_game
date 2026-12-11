"""Headless FBX round-trip validation and a Cycles contact sheet of final exports."""
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
code=(ROOT/'Tools/Blender/validate_medium_couches.py').read_text()
code=code.replace('/Couch/Medium','/Couch/Hard').replace('/Couches/Medium','/Couches/Hard').replace('/Exports/MediumCouches','/Exports/HardCouches').replace('medium_couch_03_sunset_club','hard_couch_03_midnight_penthouse').replace('MC_','HC_')
code=code.replace('2.5<dims[0]<2.9','2.20<dims[0]<2.27 and dims[1]<1.12 and dims[2]<1.35')
code=code.replace("('01  CHESTERFIELD','02  HARBOUR CHAISE','03  SUNSET CLUB')", "('01  SOVEREIGN','02  PEARL ATELIER','03  MIDNIGHT PENTHOUSE')")
code=code.replace('medium_couches_contact_sheet','hard_couches_contact_sheet').replace('MEDIUM_COUCHES_VALIDATION_PASS','HARD_COUCHES_VALIDATION_PASS')
code=code.replace('Not run: model-only delivery; no Unity Editor or prefab integration.', 'See Artifacts/HardCouches: explicit Unity batch prefab authoring, vehicle-fit renders and network validation.')
exec(compile(code,__file__,'exec'))
