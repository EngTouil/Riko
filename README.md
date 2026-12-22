# Riko

![Riko idling, flying and being held](art/pixel/riko_anim_preview.gif)

A tiny pixel-art cockatiel that lives on your Windows desktop. It sits on your windows and taskbar, flies around, naps, dances to your music, keeps you company while you focus, and gets up to a little mischief. Free, open source, and fully offline.

## Install

1. Download **RikoSetup-1.3.0.exe** from the [Releases](../../releases) page and run it.
2. Windows may say **"Windows protected your PC"** because Riko is a new app that isn't code-signed yet. Click **More info**, then **Run anyway**.
3. Riko installs just for you (no admin rights) and starts. Find it later in the Start menu.

To uninstall: Windows Settings → Apps → Riko. It asks if you also want to delete Riko's memories.

## Using Riko

- **Click** Riko to hear its song. **Drag** to pick it up, and throw it if you like.
- **Pet** it: rest your cursor on it for 2 seconds, then rub back and forth.
- **Click the tray icon** (near the clock) to open Riko's window: Home, Focus, To-do, Flock and Settings. Right-click for Sleep mode and Quit.

## What Riko does

- Wanders between your windows, waddles along them, and follows them when you move them
- Naps when you're away, wears a nightcap at night, reminds you to take breaks
- Dances to any sound playing on your PC
- Focus timer: Riko puts on its glasses and types next to you
- To-do list with progress, reordering and two-step clearing
- Mood (happy, energy, bored) and a bond that grows over about a week
- A friend: a white budgie with its own hidden personality. It lives with Riko on a branch, and visits your desktop if you want
- Mischief: borrows your cursor when you step away from your desktop, plays peekaboo, stares, taps your screen
- Little thoughts in a speech bubble when you go back to your desktop

Every feature has an off switch in Settings.

## Privacy

Riko never connects to the internet and needs no permissions. It only reads where your cursor is, *when* you last used the keyboard or mouse (never what you type), the speaker level (never records), CPU load and battery. Its memories are a few small files in `%AppData%\Riko`.

## Safe for games

While you play, Riko hides and does **nothing at all**: no cursor reading, no sound meter, no tricks, no moving anything. It goes quiet when:

- anything runs fullscreen (games, videos, presentations), also while you Alt+Tab or open a small window over it
- an anti-cheat is running: **BattlEye**, **Easy Anti-Cheat** or **Ubisoft Anti-Cheat** (they only run while their game runs, windowed games included)
- a game it knows is running: **Rainbow Six Siege**, **Valorant**, Fortnite, Counter-Strike 2, Apex Legends, League of Legends and more
- a game from your own list is running (Settings → Games)

To spot a game, Riko only reads the *names* of running programs, the same list Task Manager shows. When the game closes, Riko waits a few seconds, then flies back in and says hi.

Want to be extra safe? Settings → Games → **Close me when a game starts**: Riko quits completely instead of hiding. No program can promise what an anti-cheat will decide, so this is the safest choice.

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
- `test.bat` runs the automatic tests
- `publish.bat` makes `publish\Riko.exe` and, with [Inno Setup](https://jrsoftware.org/isdl.php) 6 or 7 installed, the installer

See [CHANGELOG.md](CHANGELOG.md) for what changed in each version.

## License

GPL-3.0. You can use, study, change and share Riko; changed versions you share must stay open source too.
