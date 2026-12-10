# Hufflepuff — AR Virtual Pet Experience

**Module:** ITD × DDA Assignment Project 1 (Diploma in Immersive Media, Year 2 Sem 2.2)  
**Theme:** Nurturing a Virtual Avatar  
**Team:** Darryl Yap & Raenyssa Lim Wan Rui 
**Web Dashboard:** [Insert Hosted Web Dashboard URL]

---

## Overview

**Hufflepuff** is an Android Augmented Reality virtual pet application built with Unity 6, AR Foundation 6, and Firebase. Players sign in, scan a physical shelter brochure to spawn **Hufflepuff** (a Siberian Husky) in their room, and raise him from **Level 1 to Level 5 (Graduation)** by responding to his live moods—feeding him, scrubbing him clean in a swipe-to-pop bubble bath, playing fetch with a physical Toy Card, tucking him into bed when sleepy, and walking with him.

All gameplay sessions sync in real time with **Firebase Authentication**, **Firebase Realtime Database**, and a hosted **Shelter Staff Web Dashboard** that displays live adoption statistics, pledges, and a real-time **2X XP Boost** switch.

---

## Platforms & Hardware Requirements

* **Mobile Device:** Android 8.0 (API 26) or higher with **Google Play Services for AR (ARCore)** support and a rear camera.
* **Editor / Development:** Unity 6 (`6000.x`) with AR Foundation 6, ARCore XR Plugin, Unity Input System, TextMeshPro, and Firebase Unity SDK 14.2.0 (`Firebase.App`, `Firebase.Auth`, `Firebase.Database`).
* **Physical Image Markers (`Assets/_Project/Markers/ShelterMarkers.asset`):**
  * `Brochure_Card` (`0.15m × 0.212m`) — spawns Hufflepuff in world space.
  * `Toy_Card` / `Treat_Card` (`0.10m × 0.141m`) — spawns the 3D toy ball (`ToyPrefab`) for object awareness and chase play.
* **Environment:** Well-lit room with a flat, textured floor surface and ~1.5–2 m of clear space. Audio enabled or headphones recommended for bark, bubble pop, and level-up cues.

---

## How to Run & Controls

### On Android (`.apk`)
1. Install `ITD_Asg1_Hufflepuff.apk` on an ARCore-supported Android phone and grant camera access.
2. On **`StartPanel`**, either **Register**, **Log in** to load saved progress, or tap **Play as guest** (uses Anonymous Auth online and falls back to Offline Mode automatically if disconnected).
3. Scan **`Brochure_Card`** on a flat floor to spawn Hufflepuff.
4. Check Hufflepuff's live mood (`MoodText` and `instructionText`) and perform the matching care action until **Level 5**.
5. On **`GraduationPanel`**, write an adoption pledge and submit to save it to Firebase and return to **`StartPanel`**.

### In Unity Editor (Testing & Shortcuts)
1. Open `Assets/_Project/Scenes/MainARScene.unity` and press **Play**.
2. Sign in or click **Play as guest** on `StartPanel`.
3. Test with either the **XR Environment** simulated tracked images or the built-in Editor keyboard shortcuts:
   * **`Space`** — Spawns Hufflepuff 2 m in front of the camera.
   * **`W`** — Simulates walking with Hufflepuff (`+5 XP`).
   * **`T`** — Tosses `ToyPrefab` left/right on the floor for Hufflepuff to spot and chase (when his mood is **Bored**).
   * **Mouse Click / Drag** — Click **Feed**, **Bathe**, or **Sleep**, and drag across bubbles during a bath to pop them.

---

## Gameplay Loop & Mood System

| Mood (`DogMood`) | Required Player Action | What Happens In-Game | XP Reward |
| :--- | :--- | :--- | :---: |
| **Hungry** | Tap **Feed** (`FeedDog()`) | Spawns `DogBowl_Flat` on the floor in front of Hufflepuff, plays eating animation (`doEat`), hearts, and bark. | `+10 XP` |
| **Dirty** | Tap **Bathe** (`StartBath()`), then swipe all 6 bubbles | Plays shower animation (`isBathing`) and 3D `bubbleParticles`, spreads 6 swipe-to-pop `BubbleUI` sprites across the screen (`SpawnBubbles()`), and tracks remaining bubbles. | `+15 XP` |
| **Bored** | Scan `Toy_Card` (or press **`T`** in Editor) | Hufflepuff turns toward the ball and barks (Object Awareness), runs over (`UpdateMovement()`), triggers `OnToyCardTouchedDog()`, hops twice (`HopRoutine()`), and bursts hearts. | `+15 XP` |
| **Sleepy** | Tap **Sleep** (`SleepDog()`) | Spawns `dogBedPrefab` beneath Hufflepuff, plays sleeping animation (`isSleeping`) for `sleepDuration`, then wakes him refreshed with hearts and bark. | `+15 XP` |
| **Any Mood** | Walk away from Hufflepuff (or press **`W`**) | Hufflepuff walks toward the player camera (`isWalking`) and awards walk XP every 2.5 seconds. | `+5 XP` |

* **Mood Pacing:** Every session starts on **Hungry**. Completing a care action puts Hufflepuff into **Happy** for 3 seconds (`NextMoodLater()`), then selects a different random need (never repeating the same need twice in a row).
* **Wrong-Action Hints:** Trying an action that does not match Hufflepuff's current mood (or while he is napping/happy) updates `instructionText` via `ShowMoodHint()` to tell the player what he needs right now.

---

## Assignment Requirements & In-Game Equivalents

### Basic AR Application (ITD Must-Haves — 40% Pool)

| Brief Requirement | Status | In-Game Equivalent (Hufflepuff) |
| :--- | :---: | :--- |
| Works in Unity Editor | Done | `MainARScene.unity` runs end-to-end in Editor Play Mode using `Space` (spawn), `W` (walk), `T` (toy ball), mouse clicks/drags for care and bubbles, and `XR Environment` simulation. |
| Clear start | Done | **`StartPanel`** start screen with Email Log in, Register, Play as guest, status text (`authStatusText`), and live adopter count (`globalAdoptersText`) before gameplay begins. |
| Clear end | Done | Reaching **Level 5** opens **`GraduationPanel`** (`"Graduated! Hufflepuff reached Level 5!"`), collects a graduation pledge (`pledgeInput`), resets session state via `SubmitPledgeAndRestart()`, and returns to **`StartPanel`**. |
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
| Sensible data structure design | Done | Structured into 3 clean root nodes: **`dogs/hufflepuff`** (`breed`, `selectedCount`, `globalLevel`, `doubleXP`), **`users/<uid>`** (`email`, `dogKey`, `dogLevel`, `currentXP`, `lastPlayed`), and **`pledges/<pushId>`** (`user`, `message`, `timestamp`). |
| Appropriately linked Authentication services | Done | `FirebaseAuth.DefaultInstance` linked for Email/Password (`SignInWithEmailAndPasswordAsync`, `CreateUserWithEmailAndPasswordAsync`) and Anonymous guest auth (`SignInAnonymouslyAsync`). |
| Interaction with Firebase Realtime Database | Done | Live `ValueChanged` listeners (`OnSelectedCountChanged`, `OnDoubleXPChanged`), save loading (`GetValueAsync` in `LoadUserProgress`), and writes (`SaveUserProgress`, `AddGlobalSelection`, `SaveDogLevel`, `SavePledge`). |
| Authentication interaction | Done | **`StartPanel`** lets players register a new account, log in to resume their saved level/XP, or enter via **Play as guest**. |
| Database JSON file filled with sample data | Done | Populated Realtime Database exported as **`DDA_Asg1_Hufflepuff_Database.json`** containing sample `dogs`, `users`, and `pledges` data. |
| In-game interaction with database shown | Done | Demonstrated live in **`DDA_Asg1_Hufflepuff_Video.mp4`** showing Unity actions updating Firebase Console and the Web Dashboard in real time. |

---

## Additional Features & In-Game Equivalents (Max 25% Cap per Module)

### ITD Additional Features (37 Marks Implemented)

| Category | Checklist Feature | Marks | Status | In-Game Equivalent (Hufflepuff) |
| :--- | :--- | :---: | :---: | :--- |
| **AR Features** | Deploy to mobile device | 2 | Done | Compiled Android build (**`ITD_Asg1_Hufflepuff.apk`**) running live on an ARCore Android phone. |
| **AR Features** | Additional AR features (Plane Detection) | 3 | Done | **`ARPlaneManager`** enabled on `XR Origin` to detect physical floor surfaces for placing and walking with Hufflepuff. |
| **AR Features** | AR objects interact with one another | 5 | Done | When **Bored**, Hufflepuff runs across the floor toward the spawned **`ToyPrefab`** (`UpdateMovement()`), collides/arrives (`DogBehaviour.OnTriggerEnter()` → `OnToyCardTouchedDog()`), hops twice (`HopRoutine()`), bursts hearts, and awards `+15 XP`. |
| **AR Features** | AR objects are aware when other AR objects appear | 5 | Done | As soon as **`Toy_Card`** enters camera tracking (`UpdateImage()`), Hufflepuff stops his current action, turns to face the ball, barks, and triggers `"Hufflepuff spotted the ball! Here he comes!"` (or a mood hint if not Bored). |
| **AR Features** | Various forms of interaction between player and AR elements | 3 | Done | 4 interaction types: **UI buttons** (`Feed`, `Bathe`, `Sleep`), **touchscreen/mouse swipe gesture** to pop bath bubbles (`UpdateBath()`), **physical walking** so Hufflepuff follows the player's camera (`UpdateMovement()`), and **multi-marker AR cards** (`Brochure_Card` + `Toy_Card`). |
| **AR Features** | Track multiple copies of the same image | 7 | Skipped | Not implemented (implemented features already exceed the 25% cap). |
| **UIUX** | Cohesive and consistent menu design | 3 | Done | Consistent warm cream, espresso, and coral palette with Fredoka & Nunito fonts across `StartPanel`, `HUDPanel`, and `GraduationPanel`. |
| **UIUX** | Custom assets | 2 | Done | Custom physical markers (`Brochure_Card.png`, `Toy_Card.png`), custom care icons (`Icon_Feed.png`, `Icon_Bathe.png`, `Icon_StarBadge.png`, `Dog_GraduationCap.png`), and custom HUD components. |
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

## Firebase Realtime Database Schema

```json
{
  "dogs": {
    "hufflepuff": {
      "breed": "Siberian Husky",
      "selectedCount": 12,
      "globalLevel": 5,
      "doubleXP": false
    }
  },
  "users": {
    "<uid>": {
      "email": "adopter@example.com",
      "dogKey": "hufflepuff",
      "dogLevel": 3,
      "currentXP": 40,
      "lastPlayed": 1765350000000
    }
  },
  "pledges": {
    "<pushId>": {
      "user": "adopter@example.com",
      "message": "Wonderful dog game!",
      "timestamp": 1765350000000
    }
  }
}
