# VRChat Lightless Kiss System

A light-free alternative to the Real Kiss System look for VRChat avatars: a fine saliva-like strand
between your lips and a partner's mouth, an activator fingertip, or an SPS3 socket/plug, plus
optional breath puffs after separating. Uses VRChat Material Contacts instead of lights.

**Requires** VRChat SDK 3.10.6+ (Material Contacts, VRC Head Chop) and VRCFury.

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

Version 0.1.17. Mouth-to-mouth and finger tested in game; SPS plug fixes in 0.1.16 not yet
re-tested; SPS sockets and original-RKS compatibility untested.

## Credits and relationship to the Real Kiss System

This project is inspired by the **Real Kiss System (RKS)** by SuperNekoya. RKS created the idea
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
supporting the original creator by buying the Real Kiss System.

## License

MIT, see [LICENSE](LICENSE). This covers the Lightless Kiss code and assets in this repository only,
not the original Real Kiss System.
