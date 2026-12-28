# Gear shop review

The starting point was ../GearShop/Pass03/Weapons-1280x720.png. At the terminal camera distance it showed two full entries and part of a third. No separate concept image was supplied.

## Pass 1
Pass01/Weapons.png and Pass01/End.png at 1280 x 720 show the first split view. Six 108-unit rows fit, down from 240 units each. The screen background obscured the new cash backing and preview panel. The lock was crowded against the cost and the inventory warning was small.

## Pass 2
Pass02/Weapons.png, Pass02/Locked.png and Pass02/Stock.png at 1280 x 720 show the corrected layer order, larger locks, wider action and centered preview artwork. The seven-digit test balance nearly touched its label. A strip of the next entry showed behind the scroll hint. The weapon preview had a large gap under its name.

## Pass 3
Pass03/Stock.png shows six whole entries with the viewport fitted to the row spacing. Pass03/Locked-Classic.png shows the revised cash spacing and shorter inventory warning. Pass03/Items-HD.png shows the selected healing effect and projected balance. Pass03/End-Wide.png shows the last entry and exact shortfall. Weapon previews now include the price.

Pass03 contains Weapons, Short, Items, Stock, End, Locked and Empty. Plain PNG names are 1280 x 720. HD is 1920 x 1080, Classic is 1440 x 1080 and Wide is 2560 x 1080. Each pass has Validation.txt.

## Scope
Unity 6000.3.10f1, graphics-enabled batch mode, isolated test project. Captured the terminal model and saved UI with the actual UI presenters, catalogue sprites and fonts. The fixture supplies the six current offers and simulated balances, purchase callbacks and extra Mk variants for the 17-entry test. Gamepad keycap state was set through the presenter. The isolated project omits world interaction and network scripts and substitutes menu settings. Unity reported missing behaviours on the outer terminal and an editor search indexing exception. The UI component check passed. No full game build, live multiplayer purchase, physical controller or host/guest test was run.
