# AIM_LOCK: Your Personal Aim Trainer (Plan in Plain English)

> An aim trainer like Aim Lab, built only for **Valorant, CS2 and Deadlock**. It has game-accurate sensitivity, practice for jiggle peeks, strafing and sprays, and drills on real map angles (Mirage A, Dust2 Long, Ascent A, and so on).

---

## 1. Short answer: can all of this be built?

**Yes. Every feature you asked for can be built by one person.** Some are easy and some take real work. None of them is impossible.

| Feature | Doable? | Difficulty | Notes |
|---|---|---|---|
| Sensitivity copied 1:1 from Valorant / CS2 / Deadlock | ✅ Yes | Easy | It's just math. Each game turns one mouse "count" into a fixed number of degrees. |
| Field of view (FOV) that matches each game | ✅ Yes | Easy | Without it, the same sens *feels* different. |
| Jiggle peeks (enemy bots that jiggle) | ✅ Yes | Medium | The bot moves out, shows a small part of its body for X ms, and moves back. |
| Strafing / counter-strafing practice | ✅ Yes | Medium | Copy each game's rule: you're only accurate once you've slowed below a certain speed. |
| Spray control (AK, M4, Vandal, Phantom…) | ✅ Yes | Medium | You need each gun's recoil pattern. You record it yourself from the real game (method below). |
| Map angle training (Mirage A site, etc.) | ✅ Yes | **Hard (lots of time)** | The code is simple. Building the 3D bomb sites is the slow part. |
| Enemies placed on real angles | ✅ Yes | Medium | Mark "angle spots" on the map, and bots spawn and peek from them. |
| Stats (reaction time, accuracy, headshot %) | ✅ Yes | Easy | Save after each run and show graphs. |
| Deadlock-style training | ✅ Yes, with differences | Medium | Deadlock is **third-person** with fast movement, so it suits tracking drills more than holding angles. |

**The one real limit: copyright.** You can't take Valorant's map files out of the game (Riot doesn't allow it, and Vanguard is risky). For CS2 and Deadlock, Valve's maps *can* be exported with a free tool, but only for your own private use. You can never share them. **The safe approach is to rebuild the bomb sites yourself as simple gray blocks ("greyboxing") with the right size and angles.** Pro teams do the same thing for practice, and for aim training it works just as well.

---

## 2. Website or Unity PC game?

### My recommendation: **Make it a Unity PC game.**

For an aim trainer, **how the mouse feels matters more than anything else.** On mouse feel and speed, a PC game beats a website.

### Side-by-side

| Topic | 🌐 Website (Three.js / Babylon.js) | 🎮 Unity PC game (Windows .exe) | Winner |
|---|---|---|---|
| **Mouse accuracy (raw input)** | Can get raw mouse input, but it works best in Chrome/Edge. Other browsers and setups may add mouse acceleration. | Reads raw mouse data straight from Windows. You get the same 1:1 result every time. | **Unity** |
| **FPS / smoothness** | The browser caps FPS at your monitor's refresh rate and adds a bit of delay. | Can run at 300–500+ FPS with no cap, VSync off, and true fullscreen. | **Unity** |
| **Input lag** | Higher, because the browser adds a layer in between. | Lower, close to a real game. | **Unity** |
| **Mouse lock annoyances** | Pressing ESC always releases the mouse, and the browser makes you wait about a second before it locks again. | You control everything. | **Unity** |
| **3D map building** | You'd build maps in Blender and load them. No built-in editor. | Built-in level tools (ProBuilder) let you draw walls and boxes right in the editor. | **Unity** |
| **Physics / hit detection** | You'd set it up yourself or pull in a library. | Built in. | **Unity** |
| **Easy to share** | Just send a link. Works on any PC. | People have to download an .exe. | **Website** |
| **Updating** | Refresh the page. | Rebuild and re-download. | **Website** |
| **Cost** | Free. | Free (Unity Personal is free until you make \$200k/year). | Tie |
| **Learning curve** | JavaScript + 3D math, all by hand. | C# + the Unity editor, with tons of tutorials. | Unity (for games) |

### When would a website be better?
Go with a website if your main goal is **sharing it with lots of people instantly** and you're fine with "almost 1:1" mouse feel. Websites like 3D Aim Trainer exist and work fine for basic drills.

### Best of both worlds
Unity can **also export to the web (WebGL)** later. So build the PC version first for the best feel, and add a web version afterwards if you want one.

> Other engines: **Godot 4** (free, open source, lighter) and **Unreal 5** (heavier, C++) would also work. Unity has the most tutorials, the easiest map tools (ProBuilder) and the gentlest C# learning curve, so it's the best pick here.

---

## 3. How each feature actually works

### 3.1 Copying sensitivity 1:1 (the most important feature)

Every shooter has a hidden number called **yaw**: how many degrees your view turns for each mouse "count" at sensitivity 1.

| Game | Yaw (degrees per count) |
|---|---|
| CS2 | 0.022 |
| Deadlock | 0.044 (exactly 2× CS2) |
| Valorant | 0.07 |

**Formula:** `turn per count = your sens × game yaw`

**Example:** Valorant sens 0.4 at 800 DPI
- Each count turns 0.4 × 0.07 = 0.028°
- A full 360° turn needs 360 ÷ 0.028 = 12,857 counts
- 12,857 ÷ 800 DPI = 16.07 inches = **40.8 cm per 360°**

In AIM_LOCK you pick **"Valorant"**, type **0.4**, and type your **DPI**. The trainer then turns exactly 0.028° per count, the same as Valorant.

It converts between games for you too: Valorant 0.4 equals **CS2 1.27** and **Deadlock 0.64**.

**FOV also has to match.** If the view is wider or narrower, the same sens *feels* faster or slower even though the 360° distance is the same. So each game profile also sets the FOV:
- Valorant: 103° wide (on 16:9), and you can't change it in the real game either.
- CS2: about 106° wide on 16:9 (CS2 counts it as "90 on 4:3").
- Deadlock: you choose (it has a slider, and it's third-person).

**How you'll know it's right:** a "360 test" screen. Swipe your mouse a set distance in the real game and in AIM_LOCK. You should end up facing the exact same way.

### 3.2 Jiggle peeking

Enemy bots that act like real players:
- **Jiggle peek:** steps out a little, shows a shoulder for 100–250 ms, and goes back. You train to not over-react, or to hit the tiny window.
- **Wide swing:** runs far out, fast. You train your reaction and flick.
- **Shoulder peek / bait:** shows only a shoulder so you waste a shot.
- **Crouch peek, jump peek, double peek** (two bots at once).

You can tune everything: how fast, how far, how long they stay out, and how random the timing is.

### 3.3 Strafing and counter-strafing

Each game has an "accuracy rule":
- **CS2:** you shoot accurately once your speed drops below about **34%** of your max speed. Tapping the opposite key (counter-strafe) gets you there in about 80 ms instead of about 200 ms.
- **Valorant:** your character stops much faster on its own, so counter-strafing matters less. There's still a speed limit you must be under.

AIM_LOCK copies these rules. If you shoot too early, the shot goes wide. After each shot it shows your **speed at the moment you fired** and **how long your counter-strafe took**, so you can see whether you're stopping properly.

### 3.4 Spray control

Each gun has a set recoil pattern (the AK goes up, then left and right). The trainer:
1. Plays the pattern when you hold the mouse button.
2. Lets you show the pattern as a dotted overlay while you learn it.
3. Scores how well you pulled down, bullet by bullet.

**Where the patterns come from:** you record them yourself. In a CS2 offline server you can turn off random spread with console commands, spray at a wall, take a screenshot and read off where each bullet hit. In Valorant, do the same in the Range. Then convert the hit spots into angles. (The technical doc explains how.)

The games also *show* recoil differently. In CS2 your screen kicks up. In Valorant the screen stays still and the bullets climb. AIM_LOCK copies that per game.

### 3.5 Map-specific angle training

This is the feature people will love most. The idea:
1. **Rebuild one bomb site at a time** as simple gray blocks with the correct sizes, starting with Mirage A, Dust2 A Long, Ascent A, Haven C, etc.
2. Use the **top-down radar image** as a guide. CS2's radar files include a scale (how many in-game units per pixel), so your walls and boxes come out at the right size.
3. **Place "angle spots"**: places where enemies usually hold or peek (Jungle, Stairs, Ticket booth, Tetris, Firebox…).
4. **Choose your spot** (e.g., "pushing A from Ramp") and the trainer spawns bots on the realistic angles in a random order.
5. Clear the site angle by angle, like a real retake or entry.

Each map comes in **two sizes of unit**:
- CS2 / Deadlock (Valve): 1 unit ≈ 1 inch.
- Valorant (Unreal): 1 unit = 1 cm.
- Unity: 1 unit = 1 meter.
The trainer converts so everything lines up.

### 3.6 Deadlock

Deadlock is different:
- **Third-person** camera over the shoulder. The trainer uses the same kind of camera.
- Heroes move fast (dash, slide, wall-jump), so **tracking** drills matter more.
- Many guns shoot **bullets that travel** instead of hitting instantly, so you have to lead targets.
- The sensitivity math is the same (yaw 0.044).

---

## 4. How to actually build it (step by step)

### Step 0: Install the tools (one day)
- **Unity Hub + the latest Unity 6 LTS** (free)
- **Visual Studio 2022 Community** or **JetBrains Rider** for C#
- **Blender** (free) for making or tweaking 3D models
- **Git + GitHub** (+ Git LFS for large files) to save your work
- Optional: **Source 2 Viewer** (free) to look at CS2/Deadlock maps as a private reference

### Step 1: Core feel (1–2 weeks) ⭐ most important
- A first-person camera driven by raw mouse input
- Sensitivity profiles (Valorant / CS2 / Deadlock) + FOV
- Shooting that hits instantly ("hitscan") with a crosshair
- Simple floating ball targets
- **Goal:** the mouse feels *exactly* like your real game. Don't move on until it does.

### Step 2: Movement + accuracy rules (1–2 weeks)
- WASD movement copying CS2-style and Valorant-style speed and stopping
- Shooting while moving makes bullets inaccurate
- Counter-strafe stats

### Step 3: Bots and peeks (2 weeks)
- Humanoid targets with head, body and leg hit zones
- Jiggle, wide, shoulder, crouch and jump peeks
- Reaction time and time-to-kill stats

### Step 4: Weapons and sprays (2 weeks)
- Weapon data (fire rate, recoil pattern, spread) for AK, M4A4, M4A1-S, Vandal, Phantom, etc.
- Spray training mode with pattern overlay and scoring

### Step 5: Map angles (ongoing, 1–2 weeks per bomb site)
- Greybox Mirage A first
- Place angle spots and choose where you play from
- Then Ascent A, Dust2 Long, and so on

### Step 6: Polish (ongoing)
- Menus, settings, history graphs, presets
- Crosshair copying (paste your Valorant/CS2 crosshair settings)
- Optional: a web version, or a scenario editor so you can make your own drills

**Rough total:** 3–4 months part-time for a solid personal version with 2–4 bomb sites.

---

## 5. Things to watch out for

| Risk | What to do |
|---|---|
| The sens "feels off" | Check: Windows "Enhance pointer precision" OFF, FOV matches, VSync OFF, fullscreen. Run the 360 test. |
| Unity stutters with 4000–8000 Hz mice | A known Unity issue. Set polling to 1000 Hz, or batch input reading (covered in the tech doc). |
| Copyright | Don't extract Valorant files. Don't share exported CS2/Deadlock maps. Greybox everything. If you ever share the app publicly, use your own names and art. Riot's rules specifically ban "simulators" of their games. |
| Building maps takes forever | Start with **one bomb site** and expand from there. |
| Game patches change recoil or speeds | Keep all numbers in editable data files, not hard-coded, so you can update them in minutes. |

---

## 6. What you'll learn along the way
C#, Unity basics, 3D math (angles, vectors, FOV), level design (greyboxing), and some game physics. All of it is useful well beyond this project.

The companion file **`AIM_LOCK_Technical_Spec_AI.md`** has all the exact formulas, data formats, folder layout and system designs that an AI (or you) can build from.
