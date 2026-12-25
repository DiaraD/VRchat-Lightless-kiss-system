# VRChat Lightless Kiss System

![The strand between the tongue and a fingertip](docs/images/strand-tongue.jpg)

![The strand stretched from the mouth to the hand](docs/images/strand-finger.jpg)

A light-free alternative to the Real Kiss System look for VRChat avatars: a fine saliva-like strand
between your lips and a partner's mouth, an activator fingertip, or an SPS3 socket/plug, plus
optional breath puffs after separating. Uses VRChat Material Contacts instead of lights.

> **Requires VRChat SDK 3.10.6 or newer** and VRCFury. Update both in the VRChat Creator Companion
> (Manage Project) before importing. On an older SDK the prefabs are not generated and Unity
> shows a message asking you to update.

## Install

Copy the `Assets/LightlessKiss` folder into your Unity project (or download a release ZIP and
extract it into the project). Prefabs are generated on first load in
`Assets/LightlessKiss/Prefabs`:

- `Lightless Kiss Mouth v<version>` (Armature Link → Head)
- `Lightless Kiss Activator` (Armature Link → Right Index Distal)

Drag both under the avatar and move the markers to the lip centre and fingertip. Optional
settings: **Tools → Lightless Kiss → Settings**. The avatar FX and menu are never modified;
VRCFury merges a separate controller and a "Lightless Kiss" submenu.

Full documentation, changelog and test plan: [`Assets/LightlessKiss/README.txt`](Assets/LightlessKiss/README.txt).

## Status

Version 0.1.18. Mouth-to-mouth and finger tested in game; SPS plug fixes in 0.1.16 not yet
re-tested; SPS sockets and original-RKS compatibility untested.

## Performance cost

What the two prefabs add to an avatar with the default settings (PC), and the
[VRChat PC rank limit](https://creators.vrchat.com/avatars/avatar-performance-ranking-system/) each stat counts against:

| Stat | Added | Excellent / Good / Medium / Poor limit |
|---|---|---|
| **Contacts** | **15** (3 senders, 12 receivers) | 8 / 16 / 24 / 32 |
| Lights | **0** | 0 / 0 / 0 / 1 |
| Particle systems | 1 (breath, max 24 particles) | 0 / 4 / 8 / 16 |
| Basic meshes | 1 (the strand) | 4 / 8 / 16 / 24 |
| Triangles | 896 | 32,000 / 70,000 |
| Material slots | 2 | 4 / 8 / 16 / 32 |
| PhysBones, constraints, skinned meshes | 0 | |
| Animators | 0 (one FX layer merged by VRCFury) | |
| Synced parameter memory | 4 bits (four menu toggles) | 256 bits available |

- **Contacts are the real cost.** 15 contacts on their own already rank "Good". On an avatar that
  already uses contacts (SPS, headpats, OSC toys), they move you noticeably toward the 32-contact
  "Poor" limit. VRChat counts disabled components too, so switching SPS or RKS listening off in
  Settings does not lower the count.
  - Mouth prefab: mouth sender and leader sender; 4 tracking receivers (mouth, finger, SPS socket,
    SPS plug); 7 touch receivers (mouth, finger, socket, plug, plug release, and 2 for original RKS
    users); 1 leader-election receiver.
  - Activator prefab: 1 sender.
  - To save contacts, delete the receivers you don't need from the mouth (for example "Touch
    MouthRks" and "Touch FingerRks" if you don't care about RKS users, or the four SPS receivers),
    then click Apply in Settings.
- **No lights.** The original system relies on lights for tracking; this one uses none, which is
  its main performance advantage. (Lights also rank an avatar "Poor" immediately.)
- **The breath particle system** prevents an "Excellent" rank on its own. Turn "Breath puffs" off
  in Settings to remove it.
- **GPU cost is negligible.** The strand is a ~500-vertex mesh rebuilt in the vertex shader and
  only drawn while a strand is active; the breath is at most 24 small particles shortly after a
  kiss.

## Credits and relationship to the Real Kiss System

This project is inspired by the [**Real Kiss System (RKS)**](https://booth.pm/ja/items/5354575) by SuperNekoya. RKS created the idea
of a kiss strand for VRChat avatars, and its look and feel are the target this project aims for.

Lightless Kiss is a separate, independently written system:

- **All code and assets are new.** The editor script, both shaders, the strand geometry, the
  highlight and the breath texture were written or are generated from scratch. No files, code,
  meshes, textures or animations from RKS are included or required.
- **It works differently.** RKS positions its strand with lights. Lightless Kiss uses VRChat
  Material Contacts and builds the strand in the shader, so it needs no lights. It also adds SPS3
  socket and plug support and is installed with VRCFury.
- **Its behaviour is deliberately modelled on RKS.** Thread thickness, droop shape, contact
  sizes, the hold-to-arm time, the fade timing and mouth-to-mouth leader election were matched
  to the original by observation and measurement, then reimplemented.
- **Optional compatibility.** It can listen to the original RKS contact tags, so RKS users can
  start your strand. RKS cannot react to Lightless Kiss in return.

This project is not affiliated with or endorsed by SuperNekoya. If you like the effect, consider
supporting the original creator by buying the [Real Kiss System on Booth](https://booth.pm/ja/items/5354575).

## License

MIT, see [LICENSE](LICENSE). This covers the Lightless Kiss code and assets in this repository only,
not the original Real Kiss System.
