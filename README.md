# Lightless Kiss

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
VRCFury merges a separate controller and a "Real Kiss System" submenu.

Full documentation, changelog and test plan: [`Assets/LightlessKiss/README.txt`](Assets/LightlessKiss/README.txt).

## Status

Version 0.1.16. Mouth-to-mouth and finger tested in game; SPS plug fixes in 0.1.16 not yet
re-tested; SPS sockets and original-RKS compatibility untested.

This is an independent implementation. It contains no files from the original Real Kiss System.
