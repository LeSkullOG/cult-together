# Flock - online co-op for Cult of the Lamb

Flock lets two people play Cult of the Lamb's own co-op over the internet, each on their own PC,
joining straight from the Steam friends list. One of you hosts from their save, the other joins as
the Lamb or the Goat & plays in the host's cult.

It uses the game's own co-op, so everything the second player does is the game's own couch co-op.
The difference is that the second player is on another machine, seeing it at full quality on their
own screen, with no video stream in between.

**Both of you need this mod installed, on the same version.** There is no way around that, the mod
is what talks to the other machine.

## This is a beta

It works, & it has been through a good few two-machine sessions with a friend, but there is a lot
still to do & you will hit things. Here is where it stands, honestly:

- The host's save is the only one that counts. The guest is a visitor in the host's cult, same as
  couch co-op. Nothing is ever written to the guest's own save.
- Most of the base stays in step live between the two screens: the shared inventory, buildings,
  followers, the quest log, upgrades, the day & the weather.
- A lot of what the guest does lands in the host's save for real: chores, planting, commanding &
  gifting followers, recruiting, hatching, repairs, the prison & daycare.
- Some things still only play on the guest's own screen. Those say **Won't count yet** on the prompt
  before you press, so you know.
- A few things are host only for now, & a guest pressing one gets a short message instead.
- One crusade at a time, & a guest's crusade does not count for the cult yet. More on both below.

If you hit a problem, tell me what happened, see "Sending me a problem" at the bottom.

## What you need

- Cult of the Lamb on Steam (PC)
- The Steam client running, & the two of you being Steam friends
- About 5 minutes

Back up your saves first. They live in:

    %USERPROFILE%\AppData\LocalLow\Massive Monster\Cult Of The Lamb\saves

Copy that folder somewhere safe. Flock never saves on the guest's machine, & the host's save is
written by the game itself as normal, but take the backup anyway, it costs nothing.

## Step 1: find your game folder

In Steam, right click Cult of the Lamb, then Manage, then Browse local files. That opens the folder
you will be dropping everything into. It usually looks like:

    ...\steamapps\common\Cult of the Lamb

You should see `Cult Of The Lamb.exe` in there. Keep this window open, & close the game if it is
running.

## Step 2: install BepInEx

BepInEx is the mod loader. Flock does not run without it.

I test on **BepInEx_win_x64_5.4.23.5.zip** from:
https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.5

Get the **win_x64** one specifically, not x86, not linux, not the Patcher. The Cult of the Lamb
BepInEx 5 Pack on Nexus is a version older (5.4.23.4) & should be fine too, but 5.4.23.5 is the one
I have tested.

Open the zip & drag everything inside it into your game folder. When you are done the game folder
should contain a `BepInEx` folder & a file called `winhttp.dll` sitting next to the exe.

Now launch the game once through Steam & let it reach the main menu, then quit. That first run is
what makes BepInEx build its folders. You will know it worked because a `BepInEx\plugins` folder
now exists.

## Step 3: install COTL API

This is the Cult of the Lamb modding API that Flock is built on. Flock needs version 0.3.4.

If you already use a mod manager, install **COTL_API** by xhayper & skip to step 4. It is on
Thunderstore & on Nexus:
https://thunderstore.io/c/cult-of-the-lamb/p/xhayper/COTL_API/

Doing it by hand instead: download the zip, open it, & copy the `plugins\io.github.xhayper.COTL_API`
folder into your game's `BepInEx\plugins` folder. You should end up with:

    Cult of the Lamb\BepInEx\plugins\io.github.xhayper.COTL_API\COTL_API.dll

## Step 4: install Flock

Open `Flock-0.1.33.zip` & drag the `BepInEx` folder inside it into your game folder. It merges with
the one that is already there, it does not replace it.

If you would rather do it by hand, the file just needs to end up here:

    Cult of the Lamb\BepInEx\plugins\Flock\Flock.dll

That is the whole install.

## Step 5: check it worked

Launch the game through Steam, not by running the exe directly. Running the exe makes the game
restart itself through Steam & you end up looking at the wrong process.

Wait for the main menu, & look for an **ONLINE** entry under Play. If it is there, you are done.

If it is not there, open this file:

    Cult of the Lamb\BepInEx\LogOutput.log

Search it for "Flock". You want to see these lines:

    Loading [Flock 0.1.33]
    Flock loaded, ... methods patched
    Steam is up as <your name>
    Online entry added to the main menu at ...

Some of them carry a lot of extra text after them, that is normal, it is there for bug reports.

Steam can take up to about 40 seconds after launch to come up, so give it a moment before deciding
it is broken.

## How to play together

Before you start, both of you set **Display Mode** to **Windowed** or **Borderless** in the game's
graphics settings. In Fullscreen the game stops the moment you alt-tab, & if the host's game goes
quiet for 20 seconds the guest gets sent back to the menu.

The host needs to be inside their own save, because you both play in the host's world. The guest
should be sitting on the main menu, not in their own save. So:

1. The host loads their save as normal & gets into the cult.
2. The host opens the pause menu & picks **ONLINE**, then **Host Lobby**.
3. The host clicks **Invite Friends**, which opens the Steam overlay. The guest can also right click
   the host in their Steam friends list & choose **Join Game**.
4. You each pick the Lamb or the Goat. Both of you can be the same one if you like. Your pick is
   locked in once the run starts.
5. The guest hits **Ready**, & the host hits **Start Run**.

It is two players. The lobby has room for more, but Start Run stays greyed while there are more than
two of you in it, because the game's co-op only has room for two.

The ONLINE entry on the main menu is for joining. You cannot start a run from there, there is no
world loaded yet, so the host uses the pause menu one.

Your friend sees "Playing Cult of the Lamb" in their friends list with a Join Game option. It will
not say anything more than that, & that is not something I can change, Steam only lets the game's
actual developer set that text.

The host's save has to be past the tutorial, meaning your first ritual & the loyalty bit straight
after it. Until then Start Run stays greyed out & the lobby tells you why. For a Winter mode save it
asks for the furnace instead, same idea.

If the two of you own different DLC, the lobby shows an orange line saying who has what. You can
still start, but DLC content can look different on each screen.

## What the guest can do

When you are both in the base, most of it works like couch co-op & lands in the host's save:

- Chores pay into the shared inventory: chopping, weeds, berries, mining, building sites, sweeping
  up poop, watering, collecting chests.
- Planting & fertilising the host's farm plots.
- Repairing a broken bed or building.
- The follower command wheel: work, gifts, meals, bless, dance, romance, sleep, the prison & daycare
  & the rest.
- Recruiting & indoctrinating new followers, & hatching eggs (the host has to be at the base for
  that one).
- Protecting a follower or a building when the lightning comes in winter.
- The shrine: spending Divine Inspiration on the upgrade tree (the temple upgrades stay the host's
  for now), & god tears once the tree is done.
- Collecting devotion from every shrine, the harvest totem, the crypt, a devotion crop & a BED_3 bed.
  It counts as the cult's XP on both screens.
- Emptying the offering shrine & the donation box into the shared inventory.
- The disciple boost shrine. A guest's hearts from it are saved for them & reach their own runs in
  a later update. It can't be claimed while the host is on a crusade.

**Won't count yet.** Some presses still only happen on the guest's own screen, & get thrown away
next time the guest goes through a door. They are not blocked, so you can still mess about with
them, but the prompt says **Won't count yet** before you press so nobody is surprised. Cooking,
shops, fuel, most stations, knucklebones & most hub characters are in this group for now. Each one
is getting picked off in the updates.

**Host only, for now.** A guest pressing one of these gets a short "Only the host can..." message &
nothing happens: sermons & rituals at the altar, building & build mode, fleeces, the
ranch, the mating tent, confessions, harvesting the host's crops & carrying the dead. A few one-time
story moments say "Not in co-op yet" instead, so a guest can never play out something on their own
screen that the host would never see.

## Crusades

**One crusade at a time.** Either of you can head out, but while one of you is on a crusade the
dungeon doors stay shut for the other, with a message saying who is out. Each game rolls its own
dungeon, so going through one together is not in this version.

**A guest's crusade is their own, for now.** It plays out fully on their screen, but nothing from it
counts for the cult yet: the loot, rescued followers & beaten bosses are dropped when the guest
walks back into the base & picks the host's world back up. The game tells them so when they arrive.
The host's crusades count as normal.

## Good to know

- Each of you has your own camera, following your own character, so you can wander apart.
- When you are in the same place the game plays by its couch co-op rules (fewer hearts each, co-op
  difficulty). When you are apart, say one of you is in the temple or off on a crusade, you each get
  the normal single-player rules until you are together again.
- If your partner walks into the temple or another area you are not in, their character disappears
  from your screen & comes back when they return. That is on purpose.
- The number over each head is the lobby order: the host is always the red 1, the guest the purple
  2, the same on both screens.
- The difficulty is the host's. The guest sees it locked in the settings, & if the host changes it
  mid-session it follows.
- You see each other walk & roll, but not each other's chore or ritual animations yet.
- The couch co-op options are hidden while you are online (the pause menu's co-op button, "Play
  co-op" at the knucklebones tables & the like). That is on purpose, they would take your controller
  away.
- If the host leaves, the guest is taken back to the main menu & nothing of the host's world is kept
  on their machine. The ONLINE screen opens by itself & says what happened.
- Nobody can join a run that has already started. If the guest drops, start a fresh lobby.

## If something goes wrong

**No ONLINE entry in the menu.** Check `BepInEx\LogOutput.log` for the Flock lines above. No lines
at all means BepInEx is not loading, so check `winhttp.dll` is next to the exe. If BepInEx loads but
Flock does not, check COTL API is installed.

**Join Game missing in the friends list.** The host has to be in a lobby that has not started yet.
You also need to be actual Steam friends.

**Someone gets bounced with a version message.** You are on different versions of Flock. Each of
you needs the same `Flock.dll`. 0.1.33 will not play with 0.1.32 or older on purpose.

**Kicked back to the menu with "Lost contact with the host".** Usually the host alt-tabbed out of
Fullscreen. Switch both of you to Windowed or Borderless, see above.

**Start Run is greyed out.** The lobby says why: the guest is not Ready yet, the host is not in a
save, the save is still in the tutorial, or there are more than two of you in the lobby.

**A line in the log says "not found".** A game update has moved something Flock hooks into. The rest
of Flock still loads, but tell me which line it was.

**Game will not start after installing.** Take the `Flock` folder back out of `BepInEx\plugins` &
try again. If the game starts then, it is Flock & I want the log.

## Uninstalling

Delete `BepInEx\plugins\Flock`. That removes Flock & leaves BepInEx & COTL API alone.

To strip everything back to a clean game, delete the `BepInEx` folder, `winhttp.dll`,
`doorstop_config.ini` & `.doorstop_version` from the game folder, then verify the game files
through Steam.

## Sending me a problem

The useful things are:

- `Cult of the Lamb\BepInEx\LogOutput.log`
- `Player.log`, `Player-prev.log` & `MMLog.log` from `%USERPROFILE%\AppData\LocalLow\Massive Monster\Cult Of The Lamb`
- What you were doing when it went wrong, roughly what time it was, & whether you were the host or
  the guest

Both machines' logs help, not just the one that broke. They get overwritten each launch, so grab
them before restarting the game.
