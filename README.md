# SwishCraft 3D — Arcade Time-Attack Basketball (Unity + Web Edition)

A complete 3D mobile & desktop basketball flick-shooting game featuring **60-second Arcade Time-Attack**, **Streak Multipliers (`x1` to `x5`)**, **Clean Swish `+2.0s` time bonuses**, **7 shifting court positions**, and **dynamic moving-hoop difficulty scaling**.

---

## Quick Start: Open & Play in Unity (Zero Scene Setup!)

1. Download **`SwishCraft-UnityProject-v1.0.0.zip`** from the [Releases page](https://github.com/Scofather/swishcraft-basketball/releases) (or clone this repo).
2. Open **Unity Hub** -> **Add project from disk** -> select the **`UnityProject`** folder (works cleanly across **Unity 2021 LTS**, **Unity 2022 LTS**, and **Unity 6**).
3. Press the **Play** button in any scene!
   - **`SwishCraftBootstrap.cs`** uses `[RuntimeInitializeOnLoadMethod]` to procedurally generate the 3D court, 16-segment compound-capsule rim, backboard, nylon net, physics materials, synthesized court audio, and mobile Canvas HUD automatically—so you will never hit broken scene GUIDs or missing-prefab errors across Unity versions.
4. To export to iOS, Android, or WebGL:
   - Open **File -> Build Settings**, switch platform to **Android** / **iOS** / **WebGL**, and click **Build**.

---

## Architecture & "Why" Behind Every Technical Choice

| Script | Responsibility & Key Engineering Rationale |
| :--- | :--- |
| `Assets/Scripts/SwishCraftBootstrap.cs` | **Zero-Fragility Scene Bootstrapping:** Spawns `SwishCraftGameManager` automatically when entering Play Mode or launching a mobile build. |
| `Assets/Scripts/BasketballFlickShooter.cs` | **85ms Rolling Swipe Window + `Screen.dpi` Normalization:** Ignores finger pause while aiming, converts pixel motion to physical inches/sec so tablets and phones feel identical, applies distance-calibrated ballistic launch + backspin torque, and uses `CollisionDetectionMode.ContinuousDynamic` to prevent rim tunneling. |
| `Assets/Scripts/HoopAssembly.cs` | **16-Capsule Compound Rim Ring:** Replaces hollow `MeshCollider`s (which are slow and glitchy on mobile) with 16 rounded `CapsuleCollider` links arranged in a circle for smooth "around-the-rim" rolls, plus net ripple animation and moving-hoop progression. |
| `Assets/Scripts/ProceduralCourtAudio.cs` | **In-Memory Audio Synthesis:** Generates crisp nylon swishes, metallic rim clangs, backboard thumps, and the arcade buzzer via `AudioClip.Create`—zero external `.wav` files required. |
| `Assets/Scripts/SwishCraftGameManager.cs` | **60s Arcade Time-Attack Loop:** Manages the shot clock, `+2.0s` clean-swish rewards, `x1–x5` streak multipliers, 7 court spots (Free Throw to Deep Logo 3PT), smooth camera glides, and `PlayerPrefs` high scores. |

---

## Play Immediately in Any Mobile or Desktop Browser

Open `WebPlayable/index.html` (or download `SwishCraft-WebPlayable-v1.0.0.html` from Releases) in any phone or desktop browser—zero server or install required!
