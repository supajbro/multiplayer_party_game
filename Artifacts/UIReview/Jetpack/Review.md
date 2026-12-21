# Jetpack HUD review

Reference is ArtSource/UI/JetpackConcept.png with the status words removed. Baseline is ../RailgunMinimal/Pass03/JetpackDetail.png. Each pass uses the saved PlayerWeaponHud prefab in headless Unity and PlayerWeaponHudView.PresentWeapon with controlled inventory values.

Each pass contains Boost.png and Cooling.png at 1920×1080 (including railgun during cooldown), Bright.png at 1280×720 with full fuel, Empty.png at 1440×1080, and Wide.png at 2560×1080 with 1% fuel. Detail files are native-size crops. Street.png and Town.png from pass 2 onward use existing Suburbs and Tunnel screenshots behind the HUD in Unity at 1920×1080.

1. Pass01 matched the six angled cells and exhaust. BrightDetail.png showed weak percentage contrast at 720p.
2. Pass02 used larger Barlow numerals with a dedicated TMP shadow material. Single digits left excessive space beside the drop. Street.png showed the clipped fallback jetpack slot text.
3. Pass03 adjusted drop placement using preferred text width and supplied a hotbar sprite. The slot number touched the icon. JetReview.log records the successful targeted run. LayoutCheck.log records the separate general HUD suite stopping on the unrelated empty delivery frame assertion.
4. Pass04 padded the slot artwork independently. Check Hotbar.png, StreetDetail.png and TownDetail.png. JetReview.log covers inventory selection, passive display, gauge fill, percentage, exhaust, cooldown rollover and item removal/reacquisition. No live network match or profiling run.
