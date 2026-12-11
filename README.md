# Hufflepuff — AR Virtual Pet Experience

**Module:** ITD × DDA Assignment Project (Diploma in Immersive Media, Year 2 Sem 2.2)  
**Theme:** Nurturing a Virtual Avatar  
**Team:** Darryl Yap & Raenyssa Lim Wan Rui  
**Unity GitHub Repository:** (https://github.com/DYapman/Hufflepuff_ASG1)  
**Hosted Web Dashboard:** (https://hufflepuff-42779.web.app/)

---

## 1. Project Overview

### What the Application Is Catering For
**Hufflepuff** is an animal shelter outreach experience built for two audiences:
* **Prospective Pet Adopters & Shelter Visitors (Mobile AR App):** Brings static printed shelter brochures to life by letting visitors spawn **Hufflepuff** (a 2-year-old playful **Siberian Husky**) into their real room and nurture him from **Level 1 to Level 5 (Graduation)** through interactive care routines.
* **Shelter Staff & Administrators (Web Dashboard):** Gives staff a real-time administrative frontend to monitor engagement (registered adopters, Hufflepuff's global level, and incoming adoption pledges) and trigger a live **2X XP Boost** event across active mobile sessions.

### What Content Is Displayed
* **Start Screen (`StartPanel`):** Brand title, live registered adopter counter (`Chosen by X adopters!`), email and password input fields, color-coded authentication status feedback (`authStatusText`), **Log in**, **Register**, and **Play as guest** buttons.
* **3D AR Experience:** A rigged, animated 3D **Siberian Husky** (`DogPrefab`) spawned from `Brochure_Card`, paired with interactive 3D props—a textured food bowl (`DogBowl_Flat`), a tracked 3D toy ball (`ToyPrefab`) spawned from `Toy_Card`, a 3D dog bed (`dogBedPrefab`), and horizontal AR floor planes (`ARFloorPlane`).
* **Live Care HUD (`HUDPanel`):** Current level (`Level 1`–`Level 5`), XP counter and slider (`X / 60 XP`), live mood readout (`Mood: Hungry / Dirty / Bored / Sleepy / Happy`), instruction/hint banner (`instructionText`), temporary coral XP/boost feedback pill (`FeedbackPill`), swipeable bath bubbles with a live remaining count (`Bubbles left: X / 6`), and bottom care buttons (**Feed**, **Bathe**, **Sleep**).
* **Graduation Screen (`GraduationPanel`):** Level 5 completion banner (`"Graduated! Hufflepuff reached Level 5!"`) and an adoption pledge form (`pledgeInput`) that saves to Firebase before resetting back to `StartPanel`.
* **Shelter Staff Web Dashboard:** Displays Hufflepuff's live shelter profile (`name`, `breed: Siberian Husky`, `age`, `personality`, `adoptionStatus`), registered adopter count (`selectedCount`), `globalLevel`, real-time graduation `pledges`, and the live `doubleXP` boost toggle.

---

## 2. Documentation & Research Done

### AR & Mobile UX Research (ITD)
* **Physical Marker & Floor Calibration:** Printed physical markers (`Brochure_Card` at `0.15m × 0.212m` and `Toy_Card` at `0.10m × 0.141m`) were tested under indoor lighting to balance scan distance and tracking stability. `ARPlaneManager` is set to **Horizontal** detection so ARCore prioritizes real floor surfaces while tracking image markers simultaneously.
* **Mood-Driven Engagement Loop:** Early prototypes with unrestricted buttons allowed players to tap one button repeatedly to reach Level 5. Introducing a rotating 4-need mood system (`Hungry`, `Dirty`, `Bored`, `Sleepy`) with a 3-second `Happy` cooldown and non-repeating rolls ensures players experience every mechanic (feeding, swipe-to-pop bathing, AR toy chasing, and sleeping) and receive clear wrong-action hints via `ShowMoodHint()`.
* **Mobile Portrait Ergonomics:** Interactive care buttons (`Feed`, `Bathe`, `Sleep`) sit in the bottom thumb-reachable zone (`careButtonsGroup`), while progression readouts sit at the top, leaving the center AR camera viewport unobstructed. During bathing, `SpawnBubbles()` distributes UI bubbles on a shuffled grid inside a dynamic safe band (`78%` width × `52%` height fallback) so bubbles never overlap top or bottom UI bars across different mobile aspect ratios.

### Full-Stack & Firebase Architecture Research (DDA)
* **Flat NoSQL Data Structure:** Firebase Realtime Database is organized into three flat top-level nodes (`dogs`, `users`, `pledges`) instead of deep nesting, allowing clean per-node security rules and `.indexOn` indexes (`selectedCount`, `globalLevel`, `dogLevel`, `lastPlayed`, `timestamp`).
* **Registered Account vs. Guest Separation:** Email/password accounts save and load personal progress under `users/<uid>` and increment `dogs/hufflepuff/selectedCount` when spawning Hufflepuff. Anonymous guest sessions (`auth.CurrentUser.IsAnonymous`) are excluded from both `users` and `selectedCount` so temporary test runs do not inflate registered adopter statistics.
* **Thread-Safe Main-Thread UI Sync:** Firebase `ValueChanged` callbacks (`OnSelectedCountChanged`, `OnDoubleXPChanged`) fire off Unity's main thread. Storing incoming values in dirty boolean flags (`updateAdoptersText`, `updateBoostText`) and refreshing UI elements inside `Update()` prevents cross-thread UI errors.
* **Resilient Auth & Seamless Offline Fallback:** `FirebaseManager.GetAuthError()` unwraps `AggregateException` to translate raw Firebase `AuthError` codes into plain-English guidance, while `EnterOffline()` automatically transitions users into playable Offline Mode if Firebase or network access is unavailable.

---

## 3. Documented Wireframes & Game Flow

### End-to-End Game & Data Flow

```text
[App Launch]
     │
     ▼
[StartPanel] ──(Live ValueChanged: dogs/hufflepuff/selectedCount)──► Adopter Counter
     ├──► Register / Log In (Email Auth)
     │        ├──► Validation / AuthError ──► Friendly message in authStatusText
     │        └──► Success ──► Load users/<uid> (dogLevel, currentXP) ──► [HUDPanel]
     └──► Play as Guest
              ├──► Online  ──► SignInAnonymouslyAsync() ──► [HUDPanel] (Level 1, temp)
              └──► Offline ──► EnterOffline() fallback  ──► [HUDPanel] (Level 1, offline)
                                                   │
                                                   ▼
                                   [Scan Floor & Brochure_Card]
                                    (ARPlaneManager + ARTrackedImageManager)
                                                   │
                                                   ▼
                           [Hufflepuff Spawns — Starts on Mood: Hungry]
                           (Email accounts only: selectedCount + 1 in Firebase)
                                                   │
                 ┌─────────────────────────────────┴─────────────────────────────────┐
                 ▼                                                                   │
    [Live Mood & Care Loop] ◄──(Web Dashboard: doubleXP toggle live)──► [Firebase RTDB]
      • Hungry  → Tap Feed      → Spawns Food Bowl + Eat Anim    (+10 XP)            │
      • Dirty   → Tap Bathe     → Swipe-to-pop 6 UI Bubbles      (+15 XP)            │
      • Bored   → Scan Toy_Card → Object Awareness + Chase + Hop (+15 XP)            │
      • Sleepy  → Tap Sleep     → Spawns Dog Bed + Sleep Anim    (+15 XP)            │
      • Any     → Walk > 1.2m   → Follows Player Camera          (+5 XP / 2.5s)      │
                 │                                                                   │
                 ▼                                                                   │
      [Mood → Happy (3s) → Rolls Different Next Need]                                │
      (Saves users/<uid> on XP gain; updates dogs/hufflepuff/globalLevel on level-up)│
                 │                                                                   │
                 ├── Level < 5 ──────────────────────────────────────────────────────┘
                 │
                 ▼ Level == 5 (240 Total XP)
         [GraduationPanel]
      • Displays Graduation Banner ("Graduated! Hufflepuff reached Level 5!")
      • Player enters Adoption Pledge → Writes pledges/<pushId> to Firebase
      • Resets users/<uid> to Level 1 / 0 XP → Clears Scene → Returns to [StartPanel]
```

### Wireframes
*(Add your exported Figma / UI wireframe screenshots at the paths below before exporting to PDF.)*

1. **Screen 1 — `StartPanel` (Authentication & Welcome):** Brand header, live `"Chosen by X adopters!"` badge, email/password TMP inputs, color-coded `authStatusText`, **Log in**, **Register**, and **Play as guest**.  
   `![StartPanel Wireframe](docs/wireframe_startpanel.png)`
2. **Screen 2 — `HUDPanel` (Active AR Gameplay):** Top status card (`LevelText`, `XpText`, `XPSlider`, `MoodText`), instruction/hint banner (`instructionText`), temporary coral `FeedbackPill`, clear central AR camera view, and bottom `careButtonsGroup` (**Feed**, **Bathe**, **Sleep**).  
   `![HUDPanel Wireframe](docs/wireframe_hudpanel.png)`
3. **Screen 3 — Bath Mini-Game Overlay (Inside `HUDPanel`):** Safe-zone `bubbleArea` populated with 6 bobbing `BubbleUI` sprites and live `BubbleCountText` (`Bubbles left: X / 6`).  
   `![Bath Overlay Wireframe](docs/wireframe_bath.png)`
4. **Screen 4 — `GraduationPanel` (End State & Pledge):** Graduation cap graphic, completion header, `pledgeInput` text box, and **Submit Pledge & Restart** button.  
   `![GraduationPanel Wireframe](docs/wireframe_graduation.png)`
5. **Web Frontend — Shelter Staff Dashboard (Desktop & Mobile Responsive):** Hufflepuff profile card, live registered adopter count, global level, real-time **2X XP Boost** switch, and live pledges feed.  
   `![Web Dashboard Wireframe](docs/wireframe_web_dashboard.png)`

---

## 4. Platforms & Hardware Requirements

* **Mobile Device (Android):**
  * Android **8.0 (API Level 26)** or higher.
  * Device with **Google Play Services for AR (ARCore)** support and a rear camera.
  * Active internet connection for Firebase Auth, cloud saves, and Web Dashboard live sync (optional — app falls back cleanly to Offline Mode when disconnected).
* **Development / Unity Editor Testing:**
  * **Unity 6 (`6000.x`)** on Windows 10/11 or macOS.
  * Packages: AR Foundation 6, ARCore XR Plugin, XR Interaction Toolkit, Unity Input System, TextMeshPro, and Firebase Unity SDK 14.2.0 (`Firebase.App`, `Firebase.Auth`, `Firebase.Database`).
* **Physical Image Markers (`Assets/_Project/Markers/ShelterMarkers.asset`):**
  * Printed **`Brochure_Card`** (`0.15m × 0.212m`) — spawns Hufflepuff in world space.
  * Printed **`Toy_Card` / `Treat_Card`** (`0.10m × 0.141m`) — spawns `ToyPrefab` for object awareness and chase play.
* **Recommended Environment:** Well-lit indoor space with a flat, textured (non-glossy) floor and ~1.5–2 m of clear walking room. Device audio or headphones recommended for bark, bubble pop, and level-up cues.

---

## 5. Detailed Instructions, Controls, Cheats & Solutions

### How to Run on Android (`.apk`)
1. Transfer and install **`ITD_Asg1_Hufflepuff.apk`** on an ARCore-supported Android phone and allow **Camera** permission.
2. On **`StartPanel`**, choose **Register** (valid email + password of at least 6 characters), **Log in** to resume saved progress, or **Play as guest**.
3. Slowly pan the camera across a well-lit, textured floor for 2–3 seconds so horizontal plane detection locks onto the floor.
4. Scan **`Brochure_Card`** placed flat on that floor to spawn Hufflepuff.
5. Follow Hufflepuff's live mood (`MoodText` and `instructionText`) until **Level 5**, submit an adoption pledge on **`GraduationPanel`**, and return to **`StartPanel`**.

### How to Run in Unity Editor
1. Open the project in **Unity 6** and load **`Assets/_Project/Scenes/MainARScene.unity`**.
2. Press **Play**.
3. Sign in, register, or click **Play as guest** on **`StartPanel`** to activate **`HUDPanel`**.
4. Use either the **XR Environment** simulated tracked images or the built-in Editor keyboard shortcuts below.

### Key Controls & Gestures

| Platform | Input / Control | Action |
| :--- | :--- | :--- |
| **Android (Mobile)** | Scan `Brochure_Card` | Spawns Hufflepuff in world space facing the camera |
| **Android (Mobile)** | Scan `Toy_Card` (or `Treat_Card`) | Spawns 3D toy ball; Hufflepuff spots it, barks, and chases it when **Bored** |
| **Android (Mobile)** | Walk `> 1.2 m` away | Hufflepuff walks toward the player camera (`+5 XP` every 2.5s) |
| **Android (Mobile)** | Tap **Feed** / **Bathe** / **Sleep** | Runs the matching care action for Hufflepuff's active mood |
| **Android (Mobile)** | Finger swipe across screen (during bath) | Pops floating UI soap bubbles |
| **Unity Editor** | **`Space`** | Spawns Hufflepuff 2 m ahead of the Editor camera |
| **Unity Editor** | **`W`** | Simulates walking with Hufflepuff (`+5 XP`) |
| **Unity Editor** | **`T`** | Tosses `ToyPrefab` left/right on the floor when **Bored** so Hufflepuff chases it |
| **Unity Editor** | **Left-Click / Mouse Drag** | Clicks **Feed**, **Bathe**, or **Sleep**, and drags across bubbles during a bath |

### Testing Shortcuts ("Game Cheats / Hacks" for Grading & QA)
* **No-Marker Editor Hotkeys:** Once `HUDPanel` is open, press **`Space`** to spawn Hufflepuff without physical markers, **`T`** whenever he is **Bored** to drop the test toy ball, and **`W`** repeatedly to grant `+5 XP` per press in any mood.
* **Live 2X XP Boost (Half the Time to Graduate):** Toggle **2X XP Boost** ON in the **Shelter Staff Web Dashboard** (or set `dogs/hufflepuff/doubleXP = true` in Firebase Console) to double every XP gain live (`+20` Feed, `+30` Bathe/Toy/Sleep, `+10` Walk).
* **Unity Inspector Pacing Overrides (`GameManager` → `ARPetManager`):**
  * Change **`Xp Per Level`** from `60` down to **`15`** to graduate from Level 1 to Level 5 in 4 care actions.
  * Change **`Bubbles To Pop`** from `6` down to **`1`** to finish baths in a single swipe.
  * Change **`Sleep Duration`** from `3.5` down to **`1.0`** for a faster nap cycle.

### Answer Key & Gameplay Solutions (Mood System)
Hufflepuff only awards care XP when the player matches his active mood (walking grants XP in any mood). Every new session starts on **Hungry**. Completing a care action switches Hufflepuff to **Happy** for **3 seconds** (`NextMoodLater()`), then rolls a different random need (never repeating the same mood twice in a row).

| Mood (`DogMood`) | Required Solution | What Happens In-Game | Normal XP | 2X Boost XP |
| :--- | :--- | :--- | :---: | :---: |
| **Hungry** | Tap **Feed** (`FeedDog()`) | Spawns `DogBowl_Flat` on the floor in front of Hufflepuff, plays eating animation (`doEat`), hearts & bark (`2.8s` chew cooldown). | `+10 XP` | `+20 XP` |
| **Dirty** | Tap **Bathe** (`StartBath()`), then swipe all 6 bubbles | Plays shower animation (`isBathing`) + 3D `bubbleParticles`, spreads 6 swipe-to-pop `BubbleUI` sprites (`SpawnBubbles()`); popping the final bubble finishes the bath. | `+15 XP` | `+30 XP` |
| **Bored** | Scan `Toy_Card` (or press **`T`** in Editor) | Hufflepuff spots the ball, turns & barks (Object Awareness), runs over (`UpdateMovement()`), triggers `OnToyCardTouchedDog()`, hops twice (`HopRoutine()`), bursts hearts (`4.0s` cooldown). | `+15 XP` | `+30 XP` |
| **Sleepy** | Tap **Sleep** (`SleepDog()`) | Spawns `dogBedPrefab` beneath Hufflepuff, plays sleeping animation (`isSleeping`) for `3.5s`, then wakes refreshed with hearts & bark. | `+15 XP` | `+30 XP` |
| **Happy** | Wait **3 seconds** (or walk) | Brief celebration cooldown before Hufflepuff picks his next mood. | — | — |
| **Any Mood** | Walk `> 1.2 m` away (or press **`W`** in Editor) | Hufflepuff walks toward the player camera (`isWalking`) and awards walk XP every `2.5s`. | `+5 XP` | `+10 XP` |

* **Wrong-Action Handling:** Trying an action that does not match Hufflepuff's current mood (or tapping while he is **Sleeping** or **Happy**) blocks XP gain and updates `instructionText` via `ShowMoodHint()` telling the player exactly what he needs right now.
* **Total XP to Graduate:** Level 1 → Level 5 requires **4 level-ups × 60 XP = 240 total XP** (or **120 base XP** with **2X XP Boost** enabled).

---

## 6. Firebase Realtime Database Schema & Rules

### Sample Data Structure (`DDA_Asg1_Hufflepuff_Database.json`)

```json
{
  "dogs": {
    "hufflepuff": {
      "name": "Hufflepuff",
      "breed": "Siberian Husky",
      "age": "2 Years",
      "personality": "Playful",
      "adoptionStatus": "Available",
      "selectedCount": 1,
      "globalLevel": 1,
      "doubleXP": false
    }
  },
  "users": {
    "<uid>": {
      "email": "adopter@example.com",
      "dogKey": "hufflepuff",
      "dogLevel": 2,
      "currentXP": 30,
      "lastPlayed": 1765350000000
    }
  },
  "pledges": {
    "sample_01": {
      "user": "raenyssa_tigermum@gmail.com",
      "message": "I pledge to not abuse my dog!",
      "timestamp": 1764400000000
    },
    "sample_02": {
      "user": "darryl_thegoat@gmail.com",
      "message": "I promise to adore my future dog!",
      "timestamp": 1764403600000
    }
  }
}
```

### Published Security Rules & Indexes

```json
{
  "rules": {
    "dogs": {
      ".read": true,
      ".indexOn": ["selectedCount", "globalLevel"],
      "$dogId": {
        "selectedCount": {
          ".write": "auth != null",
          ".validate": "newData.isNumber() && newData.val() >= 0"
        },
        "globalLevel": {
          ".write": "auth != null",
          ".validate": "newData.isNumber() && newData.val() >= 1"
        },
        "doubleXP": {
          ".write": true,
          ".validate": "newData.isBoolean()"
        }
      }
    },
    "users": {
      ".indexOn": ["dogLevel", "lastPlayed"],
      "$uid": {
        ".read": "auth != null && auth.uid == $uid",
        ".write": "auth != null && auth.uid == $uid",
        ".validate": "newData.hasChildren(['email', 'dogKey', 'dogLevel', 'currentXP', 'lastPlayed'])",
        "dogLevel": {
          ".validate": "newData.isNumber() && newData.val() >= 1"
        },
        "currentXP": {
          ".validate": "newData.isNumber() && newData.val() >= 0"
        }
      }
    },
    "pledges": {
      ".read": true,
      ".indexOn": ["timestamp"],
      "$pledgeId": {
        ".write": "auth != null",
        ".validate": "newData.hasChildren(['user', 'message', 'timestamp']) && newData.child('user').isString() && newData.child('message').isString() && newData.child('message').val().length > 0"
      }
    }
  }
}
```

---

## 7. Assignment Requirements & In-Game Equivalents

### Basic AR Application (ITD Must-Haves — 40% Pool)

| Brief Requirement | Status | In-Game Equivalent (Hufflepuff) |
| :--- | :---: | :--- |
| Works in Unity Editor | Done | `MainARScene.unity` runs end-to-end in Editor Play Mode using `Space` (spawn), `W` (walk), `T` (toy ball), mouse click/drag for care & bubbles, and `XR Environment` simulation. |
| Clear start | Done | **`StartPanel`** start screen with Email Log in, Register, Play as guest, status text (`authStatusText`), and live adopter count (`globalAdoptersText`) before gameplay begins. |
| Clear end | Done | Reaching **Level 5** opens **`GraduationPanel`** (`"Graduated! Hufflepuff reached Level 5!"`), collects a graduation pledge (`pledgeInput`), resets session/cloud state via `SubmitPledgeAndRestart()`, and returns to **`StartPanel`**. |
| Uses Image Tracking | Done | `ARTrackedImageManager` linked to `ShelterMarkers.asset` tracks **`Brochure_Card`** (spawns Hufflepuff) and **`Toy_Card` / `Treat_Card`** (spawns `ToyPrefab`). |
| Spawned objects from Image Tracking are interactable through UI | Done | Spawned **`DogPrefab`** (Hufflepuff) responds directly to the **`HUDPanel`** care buttons (**Feed**, **Bathe**, **Sleep**) inside `careButtonsGroup` with animations, 3D props, particles, and XP. |
| Overarching objective | Done | Nurture Hufflepuff from **Level 1 to Level 5 (Graduation)** by satisfying his rotating moods (`Hungry`, `Dirty`, `Bored`, `Sleepy`) and taking him for walks. |
| Indication of player progress | Done | Live **`HUDPanel`** indicators: **`LevelText`** (`Level 1`–`5`), **`XpText`** (`X / 60 XP`), **`XPSlider`** fill bar, **`MoodText`** (`Mood: Hungry/Dirty/Bored/Sleepy/Happy`), and **`BubbleCountText`** (`Bubbles left: X / 6`). |
| Feedback when player completes a task | Done | Coral **`FeedbackPill`** popups (`"Yum! +10 XP"`, `"Squeaky clean! +15 XP"`, `"Playtime! +15 XP"`, `"Good nap! +15 XP"`, `"Great walk! +5 XP"`), `instructionText` updates, `heartParticles`, `bubbleParticles`, and bark/level-up SFX. |
| Non-primitive 3D models | Done | Custom rigged 3D Siberian Husky (`Dog animationTest2.fbx`), 3D dog food bowl (`DogBowl.fbx` in `DogBowl_Flat.prefab`), 3D toy ball (`toy ball.fbx` in `ToyPrefab.prefab`), and 3D dog bed (`dogBedPrefab`). |
| 3D models are textured | Done | Textured URP materials applied to all 3D models (`Hufflepuff.mat` with `texture_diffuse.png` & `texture_metallic.png`, bowl materials, ball texture, and dog bed material). |

### Basic DDA Portion (Must-Haves — 40% Pool)

| Brief Requirement | Status | In-Game Equivalent (Hufflepuff) |
| :--- | :---: | :--- |
| Linked to Firebase Realtime Database | Done | Linked via `Assets/google-services.json`, `Assets/StreamingAssets/google-services-desktop.json`, and `FirebaseDatabase.DefaultInstance.RootReference` in **`FirebaseManager.cs`**. |
| Sensible data structure design | Done | Structured into 3 clean root nodes: **`dogs/hufflepuff`**, **`users/<uid>`**, and **`pledges/<pushId>`** with server timestamps. |
| Appropriately linked Authentication services | Done | `FirebaseAuth.DefaultInstance` linked for Email/Password (`SignInWithEmailAndPasswordAsync`, `CreateUserWithEmailAndPasswordAsync`) and Anonymous guest auth (`SignInAnonymouslyAsync`). |
| Interaction with Firebase Realtime Database | Done | Live `ValueChanged` listeners (`OnSelectedCountChanged`, `OnDoubleXPChanged`), save loading (`GetValueAsync` in `LoadUserProgress` / `FetchUserSave`), and writes (`SaveUserProgress`, `AddGlobalSelection`, `SaveDogLevel`, `SavePledge`). |
| Authentication interaction | Done | **`StartPanel`** lets players register a new account, log in to resume their saved level/XP, or enter via **Play as guest**. |
| Database JSON file filled with sample data | Done | Populated Realtime Database exported as **`DDA_Asg1_Hufflepuff_Database.json`** containing sample `dogs`, `users`, and `pledges` data. |
| In-game interaction with database shown | Done | Demonstrated live in **`DDA_Asg1_Hufflepuff_Video.mp4`** showing Unity actions updating Firebase Console and the Web Dashboard in real time. |

---

## 8. Additional Features & In-Game Equivalents (Max 25% Cap per Module)

### ITD Additional Features (37 Marks Implemented)

| Category | Checklist Feature | Marks | Status | In-Game Equivalent (Hufflepuff) |
| :--- | :--- | :---: | :---: | :--- |
| **AR Features** | Deploy to mobile device | 2 | Done | Compiled Android build (**`ITD_Asg1_Hufflepuff.apk`**) running live on an ARCore Android phone. |
| **AR Features** | Additional AR features (Plane Detection) | 3 | Done | Horizontal **`ARPlaneManager`** (`ARFloorPlane`) enabled on `XR Origin` to detect physical floor surfaces for placing and walking with Hufflepuff. |
| **AR Features** | AR objects interact with one another | 5 | Done | When **Bored**, Hufflepuff runs across the floor toward **`ToyPrefab`** (`UpdateMovement()`), collides/arrives (`DogBehaviour.OnTriggerEnter()` → `OnToyCardTouchedDog()`), hops twice (`HopRoutine()`), bursts hearts, and awards `+15 XP`. |
| **AR Features** | AR objects are aware when other AR objects appear | 5 | Done | As soon as **`Toy_Card`** enters camera tracking (`UpdateImage()`), Hufflepuff stops his current action, turns to face the ball, barks, and triggers `"Hufflepuff spotted the ball! Here he comes!"` (or a mood hint if not Bored). |
| **AR Features** | Various forms of interaction between player and AR elements | 3 | Done | 4 interaction types: **UI buttons** (`Feed`, `Bathe`, `Sleep`), **touchscreen/mouse swipe gesture** to pop bath bubbles (`UpdateBath()`), **physical walking** (`UpdateMovement()`), and **multi-marker AR cards** (`Brochure_Card` + `Toy_Card`). |
| **AR Features** | Track multiple copies of the same image | 7 | Skipped | Not implemented (implemented features already exceed the 25% cap). |
| **UIUX** | Cohesive and consistent menu design | 3 | Done | Consistent warm cream, espresso, and coral palette with Fredoka & Nunito fonts across `StartPanel`, `HUDPanel`, and `GraduationPanel`. |
| **UIUX** | Custom assets | 2 | Done | Custom physical markers (`Brochure_Card.png`, `Toy_Card.png`), custom care icons (`Icon_Feed.png`, `Icon_Bathe.png`, `Icon_Sleep.png`, `Icon_StarBadge.png`, `Dog_GraduationCap.png`), and custom HUD components. |
| **UIUX** | UI elements purposefully used and placed | 2 | Done | Top status bar (`LevelText`, `XpText`, `XPSlider`, `MoodText`), thumb-accessible bottom `careButtonsGroup`, and temporary coral `FeedbackPill` keeping the center AR viewport unobstructed. |
| **UIUX** | Considers mobile screen requirements | 3 | Done | Mobile portrait Canvas Scaler layout plus dynamic safe-zone bounds in `SpawnBubbles()` (78% width × 52% height) so swipeable bubbles never spawn over top or bottom UI bars. |
| **Game Juice** | Audio effects effectively implemented | 3 | Done | `barkSound` (`dragon-studio-free-dog-bark-419014.mp3`) on care actions/toy spotting, `levelUpSound` (`universfield-level-up-06-370051.mp3`) on level-up, and `bubblePopSound` on each popped bubble. |
| **Game Juice** | Feedback mechanisms | 3 | Done | `heartParticles`, `bubbleParticles`, live `XPSlider`, coral `FeedbackPill`, `BubbleCountText`, and `instructionText` mood prompts. |
| **Game Juice** | Responds appropriately to player actions | 3 | Done | Mood-gated care system (`Hungry`/`Dirty`/`Bored`/`Sleepy`/`Happy`) with `ShowMoodHint()` wrong-action feedback, 5 distinct animations (`Idle`, `Walking`, `Eating`, `Shower`, `Sleeping`), 3D props (`DogBowl_Flat`, `dogBedPrefab`, `ToyPrefab`), and joyful hops. |
| **Promotional** | Promotional Trailer (3) & Social Media Posts (2) | 5 | Optional | *(Change to `Done` if included in `ITD_Asg1_Promotional Materials.zip`, or `Skipped` if omitted.)* |

### DDA Additional Features (40 Marks Implemented)

| Category | Checklist Feature | Marks | Status | In-Game Equivalent (Hufflepuff) |
| :--- | :--- | :---: | :---: | :--- |
| **DDA Features** | Deploy to mobile device | 2 | Done | Compiled Android `.apk` connected live to Firebase Auth and Realtime Database. |
| **DDA Features** | Real-time database rules and indexes | 3 | Done | Published Firebase Realtime Database security rules and `.indexOn` indexes protecting and indexing `dogs`, `users`, and `pledges`. |
| **DDA Features** | Handling of User Authentication issues | 5 | Done | Empty-input and `< 6` character password validation plus `FirebaseManager.GetAuthError()` handling `InvalidEmail`, `MissingEmail`, `MissingPassword`, `WeakPassword`, `EmailAlreadyInUse`, `UserNotFound`, `WrongPassword`, `NetworkRequestFailed`, and `TooManyRequests`. |
| **DDA Features** | Sensible related web frontend that is deployed | 3 | Done | Externally hosted **Hufflepuff Shelter Staff Dashboard** (`DDA_Asg1_Hufflepuff_Web.zip`). |
| **DDA Features** | Web extension / administration frontend interacting with Firebase in real-time | 10 | Done | Staff dashboard reads live adopter counts (`selectedCount`), Hufflepuff's `breed` (`Siberian Husky`) & `globalLevel`, and graduation `pledges`, and writes `doubleXP` toggles in real time. |
| **DDA Features** | Full-fledged end-to-end integration with Web + Unity + Firebase | 5 | Done | Bidirectional sync: Unity spawns, level-ups, and graduation pledges appear live on the Web Dashboard; toggling **2X XP Boost** on the Web Dashboard triggers `"2X XP BOOST ACTIVE!"` and doubles XP gains live in Unity. |
| **UIUX** | User-friendly error messages | 3 | Done | `GetAuthError()` translates raw Firebase `AuthError` codes into plain-English guidance shown in `authStatusText` (`"No account found with that email. Try Register!"`, `"Incorrect password. Please try again."`, etc.). |
| **UIUX** | Seamless fallback mechanism for Database/Auth handling | 3 | Done | `EnterOffline()` automatically switches to playable Offline Mode if Firebase fails to connect, internet is unavailable, or anonymous auth fails, plus one-tap **Play as guest**. |
| **UIUX** | UI elements purposefully used and placed | 4 | Done | Clean `StartPanel` login/register form with color-coded status feedback (`normalColor` / `errorColor`), `HUDPanel` live progress/boost banner, and `GraduationPanel` pledge form. |
| **UIUX** | Responsive web design for web frontend | 2 | Done | Hosted Web Dashboard adapts cleanly between desktop and mobile viewports. |
| **Promotional** | Promotional Trailer (3) & Social Media Posts (2) | 5 | Optional | *(Change to `Done` if included, or `Skipped` if omitted.)* |

---

## 9. Project Structure & Key Scripts

* `Assets/_Project/Scenes/MainARScene.unity` — Main AR + UI scene.
* `Assets/_Project/Scripts/ARPetManager.cs` — Core singleton controlling AR image tracking (`OnImagesChanged`), mood loop (`DogMood`), care actions (`FeedDog`, `StartBath`, `SleepDog`, `OnToyCardTouchedDog`), swipe-to-pop bath bubbles, movement/toy chasing, XP/graduation, and Editor test shortcuts.
* `Assets/_Project/Scripts/FirebaseManager.cs` — Handles Firebase setup, Email/Password & Anonymous Auth, `GetAuthError()` messaging, `EnterOffline()` fallback, per-account save/load (`users/<uid>`), pledge submission, and live `ValueChanged` listeners synced to Unity's main thread in `Update()`.
* `Assets/_Project/Scripts/DogBehaviour.cs` — Attached to `DogPrefab`; stores Animator, ParticleSystem, AudioSource, and AudioClip references, and forwards physical toy card trigger collisions (`OnTriggerEnter`) to `ARPetManager`.
* `Assets/_Project/Markers/ShelterMarkers.asset` — XR Reference Image Library containing `Brochure_Card` and `Toy_Card` / `Treat_Card`.
* `Assets/_Project/Prefabs/` — `DogPrefab`, `DogBowl_Flat`, `ToyPrefab`, Dog Bed prefab, `ARFloorPlane`, `BubbleUI`, and `DogAnimController`.

---

## 10. Limitations & Known Bugs

* **Surface & Lighting Sensitivity:** ARCore plane detection and image tracking struggle on blank single-color tiles, glossy/reflective floors, or very dim rooms. Panning the camera over a textured floor for 2–3 seconds before scanning `Brochure_Card` produces the most stable tracking.
* **Scanning Before Plane Detection Completes:** If `Brochure_Card` is scanned before ARCore maps a floor plane beneath it, Hufflepuff spawns at the raw brochure height without a visible plane underneath until ARCore finishes mapping the surrounding floor.
* **Android Hardware Dependency:** Only Android devices supporting **Google Play Services for AR (ARCore)** can run mobile AR features; unsupported devices cannot track markers or planes (use the Unity Editor controls instead).
* **Guest & Offline Session Limits:** Guest sessions and Offline Mode intentionally do not save level/XP progress under `users/<uid>` and do not increment `selectedCount`; progress resets upon returning to `StartPanel` or closing the app.
* **Single-Copy Marker Limit:** Only one brochure marker and one toy card are tracked at a time; multiple copies of the same marker are not spawned independently.

---

## 11. Credits, References & Asset Attribution

### Original Artwork & Assets Created by Team
* **UI & Visual Design:** `StartPanel`, `HUDPanel`, and `GraduationPanel` layouts, color palette, custom care icons (`Icon_Feed`, `Icon_Bathe`, `Icon_Sleep`, `Icon_StarBadge`, `Dog_GraduationCap`), and UI bubble sprite.
* **Physical AR Markers:** Custom `Brochure_Card.png` and `Toy_Card.png` printable marker designs.
* **Application Code:** `ARPetManager.cs`, `FirebaseManager.cs`, and `DogBehaviour.cs`.
* **Web Frontend:** Responsive Shelter Staff Web Dashboard (HTML, CSS, JavaScript, Firebase RTDB integration).

### External 3D Models, Animations, Textures & Materials
* **Siberian Husky 3D Model, Textures & Animations (`Dog animationTest2.fbx`, `texture_diffuse.png`, `texture_metallic.png`):** [Insert Creator Name, Platform & Exact URL]
* **Dog Food Bowl (`DogBowl.fbx` & textures):** [Insert Creator Name, Platform & Exact URL]
* **Dog Bed 3D Model & Materials:** [Insert Creator Name, Platform & Exact URL]
* **Toy Ball (`toy ball.fbx` & textures):** [Insert Creator Name, Platform & Exact URL]

### External Audio Assets
* **Dog Bark SFX (`dragon-studio-free-dog-bark-419014.mp3`):** Dragon Studio via Pixabay — [Insert Exact Pixabay URL]
* **Level-Up Chime (`universfield-level-up-06-370051.mp3`):** Universfield via Pixabay — [Insert Exact Pixabay URL]
* **Bubble Pop SFX (if assigned):** [Insert Creator Name & URL, or remove line if using bark fallback]

### External Fonts, SDKs & Libraries
* **Typography:** Fredoka & Nunito — Google Fonts (SIL Open Font License).
* **Unity Packages:** AR Foundation 6, ARCore XR Plugin, XR Interaction Toolkit (AR Starter Assets), Unity Input System, TextMeshPro — Unity Technologies.
* **Backend SDKs:** Firebase Unity SDK 14.2.0 (`Firebase.App`, `Firebase.Auth`, `Firebase.Database`) & Firebase JS SDK — Google Firebase.

### Generative AI Citation
* **Google Gemini** was used for C# scripting assistance, AR Foundation / Firebase troubleshooting, and documentation drafting, in accordance with Ngee Ann Polytechnic School of ICT citation guidelines.
