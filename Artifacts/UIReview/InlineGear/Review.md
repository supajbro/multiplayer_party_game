# Inline gear purchase review

Reference was the direct-purchase layout in ../DirectShop/Pass01/Stock.png and the request to keep the shop usable throughout a confirmation. All captures use graphics-enabled Unity 6000.3.10f1 batch mode with the saved prefabs.

## Pass 1
Pass01/Equip.png and Pass01/Error.png at 1280 x 720 showed a success receipt alongside the cost shortfall for another purchase, or the same rejection twice. Pass01/Repeat.png split the long consumable name awkwardly. The scrollbar and bottom arrow already signal overflow, so the former cue area now hosts the receipt.

## Pass 2
Pass02/Equip.png and Pass02/Repeat.png separate the action and item onto two lines. The current item's availability message is suppressed until its receipt clears. Pass02/Error.png showed the preview price staying green beside the red row price. Long receipts also crowded the edge of the panel.

## Pass 3
Pass03/Error.png shows matching red prices. The receipt now has a little more side padding. Pass03/Buy.png, Mid.png, SecondStart.png, Repeat-HD.png and Restored-Wide.png show the sequence through a repeated purchase and expiry. Pass03/Stock-Classic.png shows seven complete rows in a 17-entry test. Plain files are 1280 x 720, HD is 1920 x 1080, Wide is 2560 x 1080 and Classic is 1440 x 1080.

Each pass includes Validation.txt. The first resolution sweep delayed the second simulated purchase beyond the receipt interval. Moving the timed sequence to a fresh frame after saving the size sweep allowed the original grouping assertion to pass. The final run passed 22 checks including focus and scroll retention after a delayed result, cash, grouped purchases, paused expiry and cue references.

The isolated fixture uses the real UI scripts and sprites with simulated catalogue state and replies. The outer terminal omits world scripts, and Unity reported an editor search indexing exception. Neither affected the UI component check or captures. The runtime scripts compiled using Unity's Roslyn response file with the missing OceanWaves source added to the temporary compile list. Live multiplayer, FishNet weaving, physical input devices and audible mix were not verified.
