# Terrarium Fisher

<img src="src/icon.png" width="96" alt="">

A companion for Terraria. It fishes for you, puts your hotbar on any key you like, follows your class build from the first day to Moon Lord, and has a wiki with guides to every boss, biome, mob, NPC and event. It can also tell you things inside the game. The wiki and guides work with the game closed.

![Fishing: a Reaver Shark is biting](docs/screenshot.png)

## Start

1. [Download Terrarium-Fisher.zip](https://github.com/luizeco1/Terrarium-Fisher/releases/latest/download/Terrarium-Fisher.zip), unzip it and open **Terrarium Fisher.exe**.
2. Start Terraria and enter your world. The app connects by itself in about ten seconds.

Updating? Put the new `Terrarium Fisher.exe` in your old folder and your totals carry over.

## Fishing

1. Choose **Everything**, or **Chosen items** and tick as many as you want.
2. In the game, close your inventory, hold your fishing pole and aim at the water.
3. Press **F6** to start. Press it again to stop.

Terraria has to stay the active window while fishing. If you switch away or open your inventory, the app waits and carries on when you're back.

- Letting an item go uses no bait, so **Chosen items** is the cheap way to hunt something rare. It can stop by itself once you have one of each.
- **Reset** clears this session's numbers, or the all-time totals too.
- Enemies are let go unless you turn on **Reel in enemies too**.
- It never reels in with a Truffle Worm, because that summons Duke Fishron.
- Without a High Test Fishing Line, one catch in seven snaps the line.
- It doesn't check for a full inventory.

## Hotkeys

![Hotkeys for a Rod of Discord, a second weapon and a potion](docs/hotkeys.png)

Give any of the ten hotbar slots its own key. A key can switch to the item, or use it once where your cursor points and switch back, which suits a Rod of Discord in a boss fight. Mouse side buttons work too.

The keys only exist while Terraria is in front and you're playing. In chat, menus, your inventory and other programs they do what they always did.

## Wiki

![The crafting tree of the Night's Edge](docs/wiki.png)

Like showing an item to the Guide, for all 6,156 items: how to get it, whether it needs Hardmode, and what it makes. Recipes grow as a tree: open a branch with **+**, drag to move around, and hold Ctrl with the wheel to zoom. Where several ingredients will do, such as Vertebrae or Rotten Chunks, the picture switches between them. Under it is a list of everything to gather. In a world, the **Carrying** filter shows just what you have on you.

Every weapon has its best modifier, with what it adds and the runner-up. Weapons are shown in use, and blocks, ores, plants and furniture the way they look in a world. Names in the texts are links to their own pages.

## Bosses

![Moon Lord and everything he drops](docs/bosses.png)

Every boss in order, how to summon it, how to win, what to bring for your class, and everything it drops. What comes out of its Treasure Bag has a box of its own. Select any item to see how to get it.

## Biomes

![The Underground Desert, with its place in the world](docs/biomes.png)

Every place in the order you'd visit it, from the Forest to the Jungle Temple: when you're ready for it, how to find it, what to do and watch out for, what to take home, and who lives there. The map shows an example world; click a place on it to read about it.

## Mobs

![The Zombie, with its strength and kinds](docs/mobs.png)

All 470 enemies, critters and bosses with their variations: where they live, when they come out, how strong they are in each difficulty, what they drop and what doesn't work on them. Search by name, place or drop.

## NPCs

![The Goblin Tinkerer: how to get him, and where he's happiest](docs/npcs.png)

Everyone who can live in your town or visit it: how to get them, the best home and neighbours for them, who they like and dislike, and everything they sell with its price. **How to get started** teaches house building, with five example houses and the exact materials for each.

![What the Angler pays for his quests](docs/angler.png)

The Angler's page has everything he pays, with your chances at the 1st, 50th and 150th quest, and where to catch each of his 41 fish.

## Events

![A Blood Moon](docs/events.png)

From the Blood Moon to the Lunar Events, with weather, parties and holidays: how each one starts, what summons it, how it ends, who turns up and what's worth getting.

## Builds

![The Queen Bee step of the Melee build: what to make next and what to gather](docs/builds.png)

Pick Melee, Ranged, Magic or Summoner and follow it through 13 steps, from the first day to after Moon Lord. In a world, the app sees what you have and says what to do next: what you can make right now, then what you're closest to, then where to find the rest.

- It counts what you carry, wear and keep in your Piggy Bank and the other personal chests, and ticks it off by itself. Upgrades count too: Lightning Boots stand for Hermes Boots.
- Chests in the world can't be read. Tick what's in them by hand.
- It moves on when a boss is beaten. **Move on** at the bottom of the page does it by hand.
- Gear your world doesn't have is left out, such as the other evil's before Hardmode, or Treasure Bag items in Classic.

## Notifications

<img src="docs/notifications.png" width="372" alt="Feral Claws dropped nearby, You can make Molten Helmet, Caught 4 Bass">

Small notes on top of the game, so you don't have to switch windows. One appears when:

- an item your build is missing drops nearby, with how far it is and which way
- you get an item for your build, or have the materials to make one
- you finish a step of your build
- you catch something, or auto fishing starts or stops, with the reason when it stops by itself

They only show while Terraria is in front, and clicks go through them.

<img src="docs/notification-settings.png" width="500" alt="The notification settings">

The gear in the bottom left corner turns them on or off and sets the corner of the screen, the sound and its volume. You can use your own `.mp3` or `.wav`. If nothing shows up in the game, turn on **Borderless Window** in Terraria's video settings.

## What it needs

- Windows 10 or 11
- The regular PC version of Terraria. It was built and tested with 1.4.6.2; older versions may not work, and tModLoader isn't supported.

Totals and choices are kept in `AutoFisher.save`, next to the app. On someone else's multiplayer server, check that automation is allowed.

## If something goes wrong

- **"Windows protected your PC"**: the app isn't signed by a registered publisher, so Windows warns about it. If you trust where you got it, choose **More info**, then **Run anyway**.
- **"F6 is already in use"**: another copy, or another program using F6, is open.
- **"Windows refused access"**: Terraria is running as administrator, so run this as administrator too, or start Terraria normally.
- For anything else, the **Activity** list on the Fishing tab shows what happened.

## How it works

The app reads the bobber, your items, the items on the ground and the bosses you've beaten from the running game's memory, and sends ordinary clicks and number keys. It has read-only access, so it can't change the game or your save. Pictures and item descriptions come from the installed game, and the moving pictures are drawn from them too. Nothing is sent over the internet; the wiki's link to terraria.wiki.gg opens in your browser.

Recipes, drops, shops, prices, fishing conditions, mobs, who likes whom, the Angler's rewards, the best modifiers and how each weapon moves were taken from the game itself. Whether an item needs Hardmode is worked out from those, and was checked against the community wiki. The guides and gear suggestions are written by hand, with the community wiki as a reference.

## Build it

`build.bat` makes the app and `dist\Terrarium-Fisher.zip` using the C# compiler that comes with Windows. `test.bat` runs the tests; its first lines list the longer checks.

| File | What's in it |
| --- | --- |
| `src/AutoFisher.cs` | Fishing decisions, reading the game, statistics |
| `src/Hotkeys.cs` | Hotkeys and switching slots |
| `src/Wiki.cs` | Items, recipes, sources and the boss guide's data |
| `src/Window.cs`, `src/*Tab.cs`, `src/Hub.cs`, `src/Window.xaml` | The window and its tabs |
| `src/Builds.cs` | The builds: where you are, what's missing and what to do next |
| `src/Notices.cs`, `src/Overlay.cs`, `src/Alerts.cs` | What the notifications say, the window and sound for them, and their settings |
| `src/CraftTree.cs` | The crafting tree |
| `src/Scenes.cs` | The pond |
| `src/Stages.cs`, `src/BossStage.cs`, `src/WeaponStage.cs`, `src/Art.cs` | The other animated scenes, put together from the game's pictures |
| `src/InWorld.cs` | Pictures of blocks, plants and furniture in a world |
| `src/Biomes.cs`, `src/WorldMap.cs`, `src/Pool.cs` | The biome guide's data, the links in texts, the map, and the Aether's pool |
| `src/Life.cs`, `src/Leaf.cs` | The data behind mobs, NPCs and events, and the parts their pages are made of |
| `src/Houses.cs` | The example houses, drawn and checked from the same plans |
| `src/data.txt`, `src/weapons.bin` | Facts from the game and recordings of its weapons, made by `tools\extract.bat` |
| `src/bosses.txt`, `src/builds.txt`, `src/biomes.txt`, `src/mobs.txt`, `src/npcs.txt`, `src/events.txt`, `src/places.txt`, `src/hardmode.txt` | The hand-written guides |
| `src/icon.py` | Draws the icon (needs Python with Pillow) |
| `tests/` | A simulated fishing game, data checks and window checks |
