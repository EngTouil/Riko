# Riko

A tiny pixel-art budgie that lives on your Windows desktop. Riko perches on window edges and the taskbar, breathes, blinks, looks at your cursor now and then, flies to a new spot every few minutes, reminds you to take breaks, wears a nightcap at night, naps when you're away, dances to music, and looks tired when your PC is working hard.

![Riko idling, flying and being held](art/pixel/riko_anim_preview.gif)

**Version 0.4** · Windows 10 and 11 · Free and open source (GPL-3.0)

## Privacy

Riko is built to be safe to leave running all day.

- **No internet.** There is no network code in the app.
- **No permissions.** No admin rights, no permission prompts, no drivers.
- **No input listening.** Riko reads where the cursor is and *when* you last used the keyboard or mouse. It never sees what you type or click. The cursor thief only *moves* the pointer with the standard Windows call (no hooks), and you can switch it off.
- **No listening.** For dancing, Riko reads only the speaker volume level (the moving bar in the Windows volume mixer). It never records or analyses sound and never uses the microphone.
- **Almost no data.** Four small files in `%AppData%\Riko`: `settings.json` (your on/off switches), `todo.json` (your to-do list), `mood.json` (how Riko feels, and your bond) and `flock.json` (Riko's friend). If "Start with Windows" is on, one entry in your user's startup list (Windows Settings → Apps → Startup). Nothing else.

Every Windows function Riko calls is listed in one file: [`src/Riko.Platform/NativeMethods.cs`](src/Riko.Platform/NativeMethods.cs).

## What Riko does

| Behavior | How |
| --- | --- |
| Flies in on first launch | Lands on the taskbar |
| Perches | On the taskbar, or on the top edge of an open window, with a landing animation (wings flared, legs forward, then a little squat) |
| Breathes and blinks | Idle animation, 2 s loop |
| Follows its window | If you move the window, Riko moves with it |
| Flies away | When its window closes, minimizes or gets covered, and every 1 to 3 minutes |
| Looks at your cursor | Turns toward it now and then when it is close |
| Drag and throw | Pick Riko up and it flaps nervously. Throw it and it keeps your throw's speed and direction, slows down and bounces off screen edges. After any release, Riko flies around for 5 to 10 seconds, then brakes with wings flared and lands on the closest edge below |
| Sleep mode | Tray icon → Sleep mode, or double-click the tray icon |
| Hides in fullscreen | Games, videos and presentations |
| Naps when you're away | After 5 minutes without keyboard or mouse; wakes up when you're back |
| Break reminders | After 30, 45 or 60 minutes of work, Riko flies next to your cursor and stretches its wings. Being away 5 minutes counts as a break |
| Night mode | From 21:00 to 06:00 Riko wears a nightcap and moves more slowly |
| Dances to music | When sound plays for a couple of seconds, Riko dances with random moves: grooves, fast grooves, spins, hops along its perch, little loop-the-loops in the air and wing waves. Never the same move twice in a row |
| Tired when the PC is busy | CPU above 80% for about 10 seconds: Riko fluffs up, blinks slowly and sweats |
| Sleepy on low battery | On battery with 20% or less: Riko crouches with its eyes almost shut |
| Main window | Click the tray icon (near the clock) to open Riko's window: **Home** (Riko live, what it's up to, and its mood bars), **Focus**, **To-do**, **Flock** and **Settings**. The ✕ only hides the window; Riko stays on your desktop |
| Focus timer | In the window's Focus tab: Short (25 + 5 min), Long (50 + 10) or Deep (90 + 15), with a big countdown ring and Pause / Stop. Riko puts on glasses and works on a tiny laptop next to your window, stays still, and stretches when it's time for a break. A Windows notification tells you when focus and break end |
| To-do list | In the window's To-do tab: add, check off and delete tasks, click anywhere on a task to check it, drag it anywhere to reorder, and watch today's progress bar. Saved in `%AppData%\Riko\todo.json` |
| Click | A quick click on Riko (without dragging) plays its own little song, and it giggles where it sits. Press and drag to pick it up. Switch in Settings |
| Petting | Rest your cursor on Riko for 2 seconds, then rub back and forth (left-right or up-down): eyes closed, it leans in and hearts float up. Ten seconds nonstop is too much: a little "!", a hop away, and Riko turns its back for a moment. Clicking is still a grab. The friend can be petted too: the shy one only for a moment, the clingy one loves it |
| Bond | Hearts on the Home page show how close you are: every day together and every petting session counts. About a week makes best friends. Close friends sometimes ride on your resting cursor (move fast and Riko flies off) |
| Feelings | Ignore Riko for 2 hours of PC time (no petting, grabbing, focus or tasks) and it sulks, head down with its back to you, until you pay it some attention. When bored, it sometimes flies next to your cursor to stare at you up close |
| Quotes | About 1 time in 2 when you go back to your desktop, Riko shares a little thought in a speech bubble: life, studying, self-care and bird wisdom, plus a few well-known sayings. The friend sometimes agrees. Switch in Settings |
| Walking | Every so often Riko waddles a little way along its perch (the friend waddles after it), so it never just stands there |
| Mood | Riko has happiness, energy and boredom. Napping restores energy, dancing and playing beat boredom, finished focus sessions and tasks make it happy. A worn-out Riko looks tired and naps sooner. Shown on the Home page |
| Flock | In the Flock tab, adopt a white budgie friend for Riko (you name it; its personality, shy or clingy, is a surprise you discover by watching). It sits next to Riko, follows it around (sometimes late), preens it, bumps heads, chases it around the screen, naps while you focus and dances with Riko. Shy friends hide behind Riko when your cursor comes close; clingy ones sometimes visit your cursor. Grab and throw it like Riko. Say goodbye and call it back any time. The tab shows its mood and what the two did together today |
| Mischief | Every time you step away (no mouse or keyboard for 10 to 15 seconds, random each time), Riko looks around curiously, makes up its mind and borrows your cursor once; if you stay away, only every few minutes. It grabs it in its claws and flies around with it for 5 to 7 seconds. Move the mouse and there's a tiny tug-of-war, then it lets go. Never during focus. A few times an hour it also plays peekaboo from the screen edge, stares at you with big eyes, or taps on the inside of your screen. The friend watches and giggles. Each has its own switch in Settings |
| Sounds | Tiny 8-bit chirps made in code: landing chirps, wing flaps, giggles, happy trills, a sleepy peep, a pop when you check a task, and a fanfare when a focus session ends. Off by default; turn them on in Settings (with a volume slider), silent during focus, presentations and fullscreen. The friend has a higher voice |
| Settings | In the window's Settings tab; changes apply right away. On first launch a welcome banner opens there |
| Start with Windows | Optional, for your user only, no admin rights |

## Run it

You need the **.NET 10 SDK**: <https://dotnet.microsoft.com/download>.

Double-click `run.bat`, or in a terminal in this folder:

```
dotnet run --project src/Riko.App -c Release
```

Left-click Riko's icon in the system tray (bottom right, you may need to click ^ to see it) to open the main window. Right-click it for **Open Riko**, **Sleep mode** and **Quit**.

With Visual Studio: open `Riko.slnx`, set **Riko.App** as the startup project, press F5.

Run the tests:

```
dotnet test
```

## Share Riko with a friend

1. Double-click `publish.bat`. It builds **one file**: `publish\Riko.exe` (about 60–80 MB, because the .NET runtime is packed inside). Your friend doesn't need to install anything.
2. Send that file (Google Drive, WeTransfer, Telegram or WhatsApp as a document; Discord's free limit is too small). Zipping it first is fine.
3. Tell your friend:
   - Put `Riko.exe` in a folder where it will stay (for example `Documents\Riko`) **before** opening it, because "Start with Windows" remembers where the file is.
   - Windows will show **"Windows protected your PC"** because the app isn't signed yet. Click **More info → Run anyway**. (Code signing comes with v1.0.)
   - To quit Riko: right-click the bird icon near the clock → Quit.

## Project layout

```
Riko.slnx
src/
  Riko.App/        WPF window, sprite player, tray icon, behavior
  Riko.Core/       pure logic: where to perch, flight paths, sprite data (unit tested)
  Riko.Platform/   the only code that talks to Windows
tests/
  Riko.Core.Tests/
assets/
  sprites/         sprite sheets (1x used by the app; 2x-4x for previews) + riko_sprites.json
  icon/            riko.ico
art/pixel/         the pixel art as text grids + the Python scripts that build the sprites
```

## Changing the art

The art is drawn as text grids in `art/pixel/make_riko_anims.py`, where each letter is a color. After editing, rebuild the sprites (needs Python 3 and Pillow):

```
pip install pillow
cd art/pixel
python make_riko_anims.py
```

## License

GPL-3.0. See [LICENSE](LICENSE). You can use, study, change and share Riko; changed versions you share must stay open source too.
