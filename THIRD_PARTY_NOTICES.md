# Third-party notices

The code in this package is MIT licensed (see `LICENSE`). The third-party models and audio listed below are by other creators and keep their own licenses. The 3D models and are used under the Creative Commons Attribution license (CC BY, https://creativecommons.org/licenses/by/4.0/). They are not covered by the MIT license.

All models were modified for this package: optimised for VRChat (texture atlasing, merged meshes, and removal of some parts), and in some cases rigged or re-pivoted for use as guns and grenades.

| Model | Author | Source | Used in |
|---|---|---|---|
| Low-Poly G17 | notcplkerry | https://sketchfab.com/3d-models/low-poly-g17-a833e0d2540e43b78dbdda3d233d71f0 | `Runtime/Models/notcplkerry/G17.fbx` |
| Low-Poly Mk18 Mod0 | notcplkerry | https://sketchfab.com/3d-models/low-poly-mk18-mod0-740cef42430643c59d0f183683e07112 | `Runtime/Models/notcplkerry/Mk18_mod0.fbx`, and the bullet mesh `Runtime/Models/notcplkerry/Bullet/Bullet.fbx` (exported from this model) |
| Low-Poly M67 | TastyTony | https://sketchfab.com/3d-models/low-poly-m67-c233d27d001d4d19aab9f35bf171f1a5 | `Runtime/Models/Grenades/M67_Grenade.fbx` |
| Low-Poly Beano T13 | TastyTony | https://sketchfab.com/3d-models/low-poly-beano-t13-777bc50195294bdab4eb6598bc01bc85 | `Runtime/Models/Grenades/T13_ImpactGrenade.fbx` |
| M84 Stun Grenade (Low-Poly) | GoldbergR | https://sketchfab.com/3d-models/m84-stun-grenade-low-poly-1e380c943a3b4f0e8b065e96ce32b4bc | `Runtime/Models/Grenades/M84_FlashGrenade.fbx` |

The dispenser icons in `Prefabs/Gun Spawner/Icons` show these models. If you redistribute the models or icons, keep this attribution with them.

## Audio under CC BY (credit required)

| Sound | Author | Source | License | Used in |
|---|---|---|---|---|
| 2 High Quality Explosions (`explode.wav`, `explodemini.wav`) | Michel Baradari | https://opengameart.org/content/2-high-quality-explosions | CC BY 3.0 (https://creativecommons.org/licenses/by/3.0/) | `Runtime/New Audio/Explosion Close Large.wav`, `Explosion Small.wav`. Resampled to 48 kHz, faded and peak-limited. |

## Generated audio (made for this package)

The six surface impact clips in `Runtime/New Audio/Bullet Impacts` (`Impact_Dirt_1-3`, `Impact_Concrete_1-3`) are synthesized from noise and sine tones by `Tools~/synth_impacts.py`. No samples or third-party recordings are used.

The four bullet fly-by clips in `Runtime/New Audio/Bullet Whizzes` (`Whizz_1-4`) are synthesized the same way by `Tools~/synth_whizzes.py`.

## Audio credits (CC0, credit optional)

These sounds are released under Creative Commons 0. No credit is required. The author of the rifle shot asked for one, so it is given here as thanks.

| Sound | Author | Source |
|---|---|---|
| An automatic rifle being shot once // punchy sounding | serøutōnin//deprivəd | https://freesound.org/people/ser%C3%B8ut%C5%8Dnin--depriv%C9%99d/sounds/855654/ |
| 37 hits/punches (`hit02`, `hit03`, `hit15`, `hit18`) | Independent.nu | https://opengameart.org/content/37-hitspunches |
| equipment clicks III (`equipment_clicks3.wav`, cut into `Clicks/split`) | LFA | https://opengameart.org/content/equipment-clicks-iii |
| Pistol Shot | LeMudCrab | https://freesound.org/s/163456/ |
| Grenade Launcher | LeMudCrab | https://freesound.org/s/163458/ |
| Shotgun Shot 02 | LilMati | https://freesound.org/s/408099/ |
| VisceralBulletImpacts | u1769092 | https://freesound.org/s/423301/ |
| Grenade Explosion SFX (medium-sized, meaty, realistic) | unfa | https://freesound.org/s/609587/ |

These two are marked public domain in their file tags:

| Sound | Author | File |
|---|---|---|
| Explosion somewhere far | Paulius Jurgelevičius | `explosion_somewhere_far.mp3` |
| Synthetic explosion 1 | Iwan Gabovitch | `synthetic_explosion_1.flac` |
