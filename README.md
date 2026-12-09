# SwishCraft 3D v2.0 — Pro Playbook Edition (Unity + Web)

A realistic 3D basketball game featuring **5 choreographed NBA/FIBA offensive plays** with articulated teammates, screens, dribble drives, collapsed help defense, **Catch-and-Shoot rhythm mechanics**, **live defensive closeouts & shot blocks**, and a **75-second Pro Playbook Time-Attack mode**.

---

## The 5 Live Basketball Plays

1. **High Pick & Pop (Top of the Key 3PT):** Set a high screen for your Point Guard at the elbow, force both defenders to blitz the ball-handler, pop back behind the 3-point arc, and shoot off the catch!
2. **Drive & Kick (Right Wing 3PT):** Your PG penetrates deep into the paint, collapsing your weak-side defender into the key before kicking a crisp chest pass out to your shooting pocket.
3. **Floppy Pin-Down Screen Curl (Left Wing 3PT):** Start beneath the rim and sprint hard around your Center's sturdy pin-down screen while your trailing defender gets hung up on the pick.
4. **Horns Give & Go (Free-Throw Elbow Pull-Up):** Cut off the high-post Horns elbow rub into the middle nail for an in-rhythm mid-range pull-up jumper.
5. **Fastbreak Trailer (Deep Logo 3PT):** Trail the transition break down center court as the defense sinks to protect the rim, catching the pitch-back for a deep 3-pointer.

---

## Quick Start in Unity (Zero Scene Setup!)

1. Download **`SwishCraft-UnityProject-v2.0.0.zip`** from [Releases](https://github.com/Scofather/swishcraft-basketball/releases/tag/v2.0.0) (or clone this repo).
2. Open **Unity Hub -> Add project from disk** -> select **`UnityProject`** (works out of the box in **Unity 2021 LTS**, **Unity 2022 LTS**, and **Unity 6**).
3. Press **Play** in any empty scene — `SwishCraftBootstrap.cs` automatically builds the parquet arena court, 16-capsule rim, articulated teammates & defenders, synthesized court audio, and HUD!

---

## Key Scripts & Realism Engineering

- `Assets/Scripts/CourtPlayerActor.cs`: Articulated 3D teammates and defenders with stride animation, screening stance, live dribbling, and vertical shot-contest closeout jumps.
- `Assets/Scripts/BasketballPlayDirector.cs`: Multi-stage offensive play choreographer (`DevelopingAction` -> `CrispPassInFlight` -> `CatchAndShootLive` -> `ShotReleased`) + real-time 3D defensive proximity contest meter.
- `Assets/Scripts/BasketballFlickShooter.cs`: `Screen.dpi`-normalized 85ms flick release window, jump-shot gather elevation, Catch-and-Shoot rhythm tracking (`< 0.95s`), defensive closeout pressure, and shot-block collisions.
- `Assets/Scripts/HoopAssembly.cs`: 16-segment compound `CapsuleCollider` steel rim ring + backboard + nylon net ripple.
- `Assets/Scripts/ProceduralCourtAudio.cs`: Zero-dependency synthesized swishes, rim clangs, leather catch pops, pass whooshes, and game buzzer.
