# Riko

![Riko idling, flying and being held](art/pixel/riko_anim_preview.gif)

A tiny pixel-art cockatiel that lives on your Windows desktop. Riko sits on your windows, naps, sings, dances to your music, keeps you company while you focus, and gets up to a little mischief. Free, open source, and fully offline.

**[Download the newest version](../../releases/latest)** for Windows, or visit **[Riko's website](https://engtouil.github.io/Riko/)**

| Home: Riko's own room | At night, by the fire |
|:---:|:---:|
| ![Riko on a ring swing in his decorated room](docs/home.png) | ![A log cabin on a snowy night, lit by a fireplace and a lantern](docs/home-night.png) |
| **The little shop: try before you buy** | **Decorate: put everything where you like** |
| ![Riko tries on a wizard hat in front of the mirror, Rika is behind the counter](docs/shop.png) | ![Riko's room with a box of furniture under it](docs/decorate.png) |
| **Focus: he works next to you** | **Garden: every session grows a plant** |
| ![Riko typing at his desk under a chalkboard with the time](docs/focus.png) | ![Shelves full of pixel-art plants](docs/garden.png) |
| **To-do** | **Flock: Riko and his friend Rika** |
| ![A to-do list with stars and progress](docs/todo.png) | ![The two birds on a snowy branch with a lantern](docs/flock-night.png) |
| **Games: a shelf full of toys** | **Four in a row, with Rika watching** |
| ![Four toy boxes on a shelf with the two birds on top](docs/games.png) | ![Riko and the friend at a table with a board of berries and seeds](docs/four-in-a-row.png) |

## Install

1. Download the newest **RikoSetup** file from the [Releases](../../releases/latest) page and run it.
2. Windows may say **"Windows protected your PC"** because Riko is a new app that isn't code-signed yet. Click **More info**, then **Run anyway**.
3. Riko installs just for you (no admin rights) and starts. Find it later in the Start menu.

Updating? Quit Riko first (right-click its icon near the clock → Quit), then run the new installer over the old one. Your tasks and Riko's memories stay.

To uninstall: Windows Settings → Apps → Riko. It asks if you also want to delete Riko's memories.

## Using Riko

- **Click** Riko to hear its song. **Drag** to pick it up, and throw it if you like.
- **Pet** it: rest your cursor on it for 2 seconds, then rub back and forth.
- **Click the tray icon** (near the clock) to open Riko's window: Home, Focus, To-do, Flock, Games and Settings. Right-click for Sleep mode and Quit.

## What Riko does

On your desktop:

- Wanders between your windows, waddles along them, and follows them when you move them
- Sings when you click it, dances to the music playing on your PC
- Naps when you're away, wears a nightcap at night, reminds you to take breaks
- Little thoughts in a speech bubble when you go back to your desktop
- Sits on top of its own window while you use it
- Mischief: borrows your cursor when you step away, plays peekaboo, taps your screen

In its window:

- **Home:** a room to live in. Pet Riko, fill the bowl, switch the lamps on and off, and play soft music on his record player. Outside the window are the real season and time of day, with its own little weather. The closer you two are, the more Riko gets for its room
- **The little shop:** one seed for every minute Riko is here, up to 200 a day. Buy hats and glasses for both birds, new feather colors, and 39 things for the room. No real money anywhere
- **Little surprises:** about twice a week a letter, some seeds or a small treasure waits on his floor. And sometimes something rare happens: a shooting star, a butterfly, a rainbow
- **Decorate:** drag the furniture where you like. Riko sleeps in his new bed, rocks on his horse, and every lamp really lights the place where it stands
- **Focus:** a timer of 25, 50 or 90 minutes on Riko's chalkboard. Every session grows a plant for your garden: 13 kinds, some of them rare
- **To-do:** stars, smooth dragging, "Focus on this", undo, and a whole list pasted at once
- **Games:** rock paper scissors, four in a row, which cup and memory, against Riko or his friend, from Easy to Extreme. He never cheats
- **Flock:** Riko and its friend live on a branch outside. The better friends they are, the more they do together, and the friend visits your desktop if you want
- **Special days:** a cake and party hats on your birthday, fireworks for New Year, lanterns for Ramadan and Eid
- **Settings:** quiet, normal or playful, light or dark mode, and a backup of your Riko in one file

Every feature has an off switch in Settings.

## Privacy

Riko never connects to the internet and needs no permissions. It only reads where your cursor is, *when* you last used the keyboard or mouse (never what you type), the speaker level (never records), CPU load and battery. Its memories (your name and birthday too, if you told it) are a few small files in `%AppData%\Riko`.

## Safe for games

While you play, Riko hides and does **nothing at all**: no cursor reading, no sound meter, no tricks, no moving anything. It goes quiet when:

- a window fills the screen (maximized, or a fullscreen app or video), also while you Alt+Tab or open a small window over it. You can switch this one off in Settings; the ones below always count
- a fullscreen game or a presentation is running
- an anti-cheat is running: **BattlEye**, **Easy Anti-Cheat** or **Ubisoft Anti-Cheat** (they only run while their game runs, windowed games included)
- a game it knows is running: **Rainbow Six Siege**, **Valorant**, Fortnite, Counter-Strike 2, Apex Legends, League of Legends and more
- a game from your own list is running (Settings → PC games)

To spot a game, Riko only reads the *names* of running programs, the same list Task Manager shows. When the game closes, Riko waits a few seconds, then flies back in and says hi.

Want to be extra safe? Settings → PC games → **Close me when a game starts**: Riko quits completely instead of hiding. No program can promise what an anti-cheat will decide, so this is the safest choice.

Things Riko **never** does, game or not:

- open, read or write another program's memory, or inject anything into it
- install a driver or run as admin
- hook your keyboard or mouse, or record what you type or click
- send fake clicks or key presses
- move your cursor while any app or game is in front (the Cursor thief only plays when your desktop is in front, and you can switch it off)

No app can promise how every anti-cheat will judge it, because their rules are private. What Riko can promise is that it stays out of the way and does nothing while you play.

## Build it yourself

Needs the [.NET 10 SDK](https://dotnet.microsoft.com/download) on Windows.

- `run.bat` builds and starts Riko
- `tools\try-surprises.bat` starts Riko with the next surprise right away
- `tools\test.bat` runs the automatic tests
- `publish.bat` makes `publish\Riko.exe` and, with [Inno Setup](https://jrsoftware.org/isdl.php) 6 or 7 installed, the installer

The three songs of the record player and the small sounds come with the released app only. They were made with ElevenLabs and are not part of the source code or its license. Without them everything else works.

See [CHANGELOG.md](CHANGELOG.md) for what changed in each version.

## License

GPL-3.0. You can use, study, change and share Riko; changed versions you share must stay open source too.
