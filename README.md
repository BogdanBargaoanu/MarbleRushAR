# Marble Rush AR – Phase II functional prototype

Unity 6000.6.12f1, built-in render pipeline, AR Foundation 6.6 + ARCore (Android).
All content (geometry, materials, sounds, UI) is generated from code, so there are no external art or audio assets.

## Opening the project
1. Unity Hub > Add > `c:\master\an2\vr\MarbleRushAR`.
2. Open `Assets/MarbleRush/Scenes/Main.unity`.
3. If the scene or materials are ever missing, run **Marble Rush > Setup Project** from the menu. It rebuilds the scene, materials, plane prefab, XR settings and player settings.

## Building for the phone (needed for the recording)
1. Unity Hub > Installs > 6000.6.12f1 > Add modules > **Android Build Support** (with OpenJDK and Android SDK & NDK).
2. On the phone, enable Developer options + USB debugging and connect it over USB.
3. Run **Marble Rush > Build and Run on Android device**. The other option, **Build Android APK**, writes `Builds/MarbleRushAR.apk`.
4. To record, use the phone's built-in screen recorder (it captures game audio too).

## Running without a phone
* Pressing Play in the editor starts **XR Simulation** (a simulated room with detectable planes). Move with right mouse button + WASD/QE.
* If no XR runtime is active, the game switches to a **desktop fallback**: a virtual table with a "real" mug that the depth scanner can detect.
* Mouse controls: click = tap, drag = drag, hold = long press (delete), scroll wheel = rotate 15°, Ctrl+scroll = pinch.

## Phase II requirements and where they are implemented
| Requirement | Implementation |
|---|---|
| AR scene and tracking configuration | `ARSession`, `XROrigin`, `ARPlaneManager` (horizontal), `ARRaycastManager`, `ARAnchorManager`, `AROcclusionManager` (environment depth), light estimation. See `Scripts/AR/ARServices.cs` and `Editor/ProjectSetup.cs` |
| Placement of virtual objects in the real environment | Reticle, then tap to place the playfield. Drag, pinch and twist adjust it, then **Start Building** anchors it. All pieces are children of the anchor. **Re-anchor** is in Settings |
| Core mechanics | Limited piece budget (Ramp, Bridge, Bumper, Booster), Play/Stop, physics marble, stars and score (`GameManager`, `Piece`, `Marble`) |
| User–virtual object interaction | Toolbar, ghost preview (green/red), socket snapping, drag, two-finger twist in 15° steps, long press or Delete (`BuildController`, `GestureInput`) |
| Virtual objects ↔ real environment | Marble rolls on the real table (with rolling resistance) and collides with real objects registered through the Depth API (**Scan Object**) or a manual proxy box (**Add Box**). Depth occlusion hides virtual objects behind real ones, and virtual shadows fall on the real table (`ObstacleScanner`, `RealObstacle`, `ShadowCatcher.shader`) |
| Visual, audio, haptic feedback | Particles (sparks, bursts, confetti, dissolve), pop and punch animations, synthesised sounds (`ProceduralAudio`), Android vibration (`Haptics`), floating score toasts |
| One complete end-to-end scenario | Scan, place, build, play, result, retry/next, across 3 levels (Tutorial, Real Obstacle, Chain Reaction) |

## Suggested recording script (about 2–3 min)
1. Launch the app, show the title screen, then select **1 – Tutorial**.
2. Move the phone over the table until the grid appears, then tap to place the playfield. Drag, pinch and twist it, then tap **Start Building**.
3. Tap **Ramp**, aim the reticle next to S (it snaps), then tap to place. Press **PLAY**. The marble collects the coins, reaches the cup, and the 3-star screen appears.
4. **Next Level**. Put a mug about 30 cm to the right of the start, in line with it. Aim at the mug, tap **Scan Object**, and the orange outline appears. Place a ramp and press **PLAY**. The marble hits the real mug (sparks, sound, vibration) and is deflected. If it misses, move the mug, rescan, and retry.
5. Walk around so the mug hides part of the track (occlusion).
6. **Level 3**: ramp, then booster on the switch line turned towards the fenced cup. The switch opens the gate, and the marble goes through the booster into the cup.

## Tests
Play mode tests in `Assets/MarbleRush/Tests` cover snapping, failing and solved runs for each level, gate logic and depth scanning. To run them all with a timeout: `powershell -File Tools\run-tests.ps1 -Tests MarbleRush.Tests.GameplayTests`.
