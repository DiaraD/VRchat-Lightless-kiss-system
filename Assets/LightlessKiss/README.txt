LIGHTLESS KISS 0.1.18 — CLEAR MESSAGE ON OLD VRCHAT SDKS
Standalone, light-free alternative to the Real Kiss System look for VRChat.
*** REQUIRES VRCHAT SDK 3.10.6 OR NEWER *** (Material Contacts) and VRCFury.
On an older SDK nothing is generated: update "VRChat SDK - Base" and
"VRChat SDK - Avatars" in the VRChat Creator Companion first.

INSTALL
Extract this ZIP into the Unity project (it contains the Assets folder).
Prefabs are generated on first load in Assets/LightlessKiss/Prefabs:
  Lightless Kiss Mouth v0.1.18   (Armature Link -> Head)
  Lightless Kiss Activator       (Armature Link -> Right Index Distal)
Drag both directly under the avatar and move their markers to the lip centre
and fingertip in the Scene view. Tools > Lightless Kiss > Generate or locate
prefabs regenerates them if needed. The avatar FX and expression menu are
never modified; VRCFury Full Controller merges a separate controller/menu.

UPGRADING FROM 0.1.17 OR EARLIER
Easiest: delete the old mouth from the avatar and drag in the new
"Lightless Kiss Mouth v0.1.18" prefab. Or keep it: Tools > Lightless Kiss >
Settings, drag the old mouth in, click "Reset zones, look and timing to
original-like preset", then Apply settings. Apply rebuilds the controller
(new timing logic), adds breath and the first-person Head Chop entry, and
keeps the existing parameter IDs so saved menu choices survive.

WHAT CHANGED IN 0.1.18
- On a VRChat SDK older than 3.10.6 the script no longer fails to compile
  with errors about writeToMaterials / shaderTargetRenderers. It now shows
  one clear message telling you to update the SDK in VCC. (The shader's
  VRCContacts.cginc include error remains until the SDK is updated.)
- Verified to compile against Unity 2022.3.22f1 and VRChat SDK 3.10.7.

WHAT CHANGED IN 0.1.17
- The in-game submenu is now called "Lightless Kiss" (was "Real Kiss
  System"), so it is not confused with the original product. Saved menu
  choices are unaffected. Existing mouths: open Settings and Apply once.

WHAT CHANGED IN 0.1.16
- SPS plugs: a plug's touch contact is a capsule along the whole shaft
  (VRCFury TPS_Pen_Close), which flickers as it slides along the face.
  * Release band: touch at the SPS zone (4 cm), release only beyond 1.4x
    (5.6 cm), via a second receiver "Touch PlugRelease".
  * Tolerant arming: the 1 s hold no longer restarts on a one-frame drop;
    it aborts only when the plug leaves the release band.
  * Priority: while a plug touches (SPS Activation + SPS Plugs on), the
    finger cannot start, an arming finger hands over to the plug, and a
    finger strand transfers to the plug. Fixes the finger/plug swapping
    (the plug owner's guiding hand is usually inside the finger zone).
- Testing your own plug requires "Allow own SPS3 plugs" in Settings.

WHAT CHANGED IN 0.1.15
- SPS zone 4 cm (was 1.5 cm), release 5.6 cm. The original's DPS contacts
  are 3 cm + 3 cm; SPS plug close capsules already span the shaft, so 4 cm
  is roomy without triggering from afar. Adjustable up to 8 cm.
- "Listen to original RKS tags" is ON by default (new prefab and preset).
  RKS users start your strand at the same distances as Lightless Kiss users
  (compensated receivers). One-way: their RKS cannot react to you.

WHAT CHANGED IN 0.1.14
- Fix: breath was invisible in 0.1.13. Hiding puffs during contact animated
  only the alpha of the breath colour, which can zero the colour (additive
  black = invisible). It now animates a separate _Fade value instead.
- Breath is hidden in your OWN first-person view by default (no fog in your
  face); check it in a mirror, or enable "Breath visible in first person".

WHAT CHANGED IN 0.1.13
- Breath is emitted only after a separation (after "Breath delay after
  separating", default 1 s; set 0 for a puff right at separation).
- Touching again (arming or held) hides any puffs still in the air with a
  quick fade, so no steam is visible while kissing.

WHAT CHANGED IN 0.1.12
- Zones use the original asset's baseline: its mouth sender, activator
  sender and receivers are 3 cm spheres (6 cm centre distance). Mouth and
  finger zones are now 5.8 cm (+2 mm sender = 6 cm). Release at 1.4x.
- Breath no longer plays while kissing; a few puffs start ~1 s after the
  mouths/finger separate (both sides exhale in mouth-to-mouth).
- Base opacity 34.5% (was 30%, +15%).
- Lifetime after separation 6 s (was 5 s): slower droop and fade.

WHAT CHANGED IN 0.1.11
- Separate activation zones. Mouth-to-mouth 5 cm (arms when lip markers are
  within ~5.2 cm; the original is ~6 cm), finger 2.5 cm, SPS 1.5 cm.
  Generous enough for muzzles, different head sizes and imprecise markers;
  the hold-to-arm time still stops passing faces/hands from triggering.
- Tolerant arming: during the hold, wobbling out of the zone does not reset
  it; only leaving the release distance (1.4x the zone) aborts.
- Mouth-to-mouth leader election (like the original): when both people use
  Lightless Kiss, exactly one side draws the strand. Each side claims at a
  random moment during the hold; the side that sees the other's claim first
  follows (breath only). Simultaneous claims back off and retry. The strand
  typically appears ~0.5 s after touching (95% within ~1.1 s). If the leader
  drops out while still touching, the follower takes over.
  Users still on 0.1.10 or older have no election: you may see two strands.
- Original RKS tags (optional) use separate touch receivers shrunk by the
  2.8 cm larger RKS sender, so RKS users must come equally close.

WHAT CHANGED IN 0.1.10
Look (measured from the reference asset, independently implemented):
- Thread radius 0.12 mm (was 1.8 mm, ~15x too thick). The reference mesh is
  scaled 0.015, giving a ~0.23 mm thread with ~1.3 mm droplets at the ends.
- End droplets (0.65 mm) taper into the thread over the outer ~fifth.
- Base opacity 30% white, premultiplied, with tiny view-space sparkle
  highlights and a faint rim (procedural, no texture), like a matcap.
- Hanging-chain (cosh) droop instead of a parabola; depth grows with an
  ease-out curve to ~2.5-3 cm. Short strands droop proportionally less.
- Opacity eases to exactly zero over the lifetime (no abrupt cut). Near the
  end the thread thins, beads slightly, breaks just past the middle and the
  loose ends hang and taper away.
- Sub-pixel threads are drawn at >= 0.6 px with reduced opacity (coverage
  preserved), so the line stays steady instead of breaking up.
- Mild world-light influence (light probes / main light colour only) so the
  strand does not glow in dark worlds. No lights are created or required.
Timing (matches the reference state logic):
- Ready -> touch and hold 1 s to arm -> Held (contact can be held forever,
  no countdown) -> separation starts the full 5 s lifetime -> fade -> cooldown.
- Touch starts at the activation distance; release needs 1.4x that distance
  (hysteresis). Touching again during the lifetime returns to Held and resets
  it. Leaving the reach fades out over the last 20% of the reach.
Breath:
- Soft additive puffs at the lips (0.1.12: only after the kiss, starting
  ~1 s after separating). Puffs live ~4.5 s and
  fade out naturally; nothing pops when the interaction ends.
- Hidden in your own first-person view by default (no fog in your face),
  visible in mirrors and to others. Optional toggle in Settings.
First person:
- VRChat shrinks the Head bone in first person, which collapsed the strand
  and culled it. The mouth now carries a VRC Head Chop entry keeping the
  Strand at full size, and the shader falls back to the installed scale if
  the head is shrunk anyway. Toggle: "Strand visible in first person".
Maintenance:
- New installations use a fixed parameter prefix (LK_00000000a1); Apply keeps
  whatever prefix an installation already has. Menu choices persist.
- Prefab path carries the version, so new defaults are never blocked by an
  older generated prefab.
- Generated assets per Apply go to Prefabs/Generated/Applied/<name> <time>.

IN-GAME MENU (Lightless Kiss submenu, saved and synced)
  Kiss Enabled       ON   Master for normal mouth/finger and SPS effects.
  SPS Activation     OFF  Master for SPS interactions only.
  SPS Sockets        ON   Requires SPS Activation and Kiss Enabled.
  SPS Plugs          ON   Requires SPS Activation and Kiss Enabled.
Disabled inputs neither trigger nor block release/re-arming. Master off
cancels everything immediately and disables the outgoing mouth sender. The
finger activator is independent.

SETTINGS (Tools > Lightless Kiss > Settings)
Reach, activation distance, hold-before-arming, thread and droplet radius,
tint/opacity, highlight, thickness variation, maximum droop, lifetime,
cooldown, break-before-fading, breath, first-person visibility, SPS inputs
and channels, original RKS tags. The window reads the real installed values
(recognised by components and shaders, not names) and edits in place.

DEFAULTS
reach .45 m | zones: mouth .058 m (release .081), finger .058 m (release
.081), SPS .04 m | arm hold 1 s (mouth-to-mouth 0.45-1 s) | lifetime 6 s
| cooldown 1 s | thread .12 mm | droplet .65 mm | opacity .345 | highlight 5 |
max droop .032 m | breath on (hidden in own first person).

TEST PLAN (priority)
- Two Lightless Kiss users kiss repeatedly from different angles: it arms
  without precise aiming, and only ONE strand is visible (check from both
  views and a third person / mirror).
- Kiss, have the leader turn Kiss Enabled off while touching: the other
  side takes over after a moment.
- First person: touch your own lips with the activator, hold 1 s, pull away.
  The strand must be visible from your own view and in a mirror.
- Hold contact for 8+ s, then separate: full ~6 s droop and fade follows.
- Re-touch during the fade: it returns to the held state; separate again.
- Wiggle around the activation boundary while arming and while held: no
  reset of the hold, no flicker between held/extend.
- Finger near but not touching (inside reach): never activates.
- Look at thickness at arm's length and close up in a mirror: fine thread,
  small droplets at the ends, no thick white ribbon.
- Breath: no puffs while kissing; puffs appear ~1 s after separating,
  fade softly, never pop.
- Remote: another player sees the same timing on your avatar.
- Menu: Kiss Enabled off mid-strand -> disappears; SPS off -> SPS inputs
  ignored and cannot block normal release.
- SPS3 (Legacy Mode off): socket "head" and plug "_public" as in 0.1.9.

LIMITATIONS
Source/static checks only: Unity compilation, generation, animator timings,
VRCFury merge and VRChat network behaviour not tested by the author.
VRC Head Chop field names are written via SerializedObject; if a future SDK
renames them, Settings shows a note and the shader's scale fallback still
keeps the geometry correct (the renderer may then be culled locally).
Multiple nearby targets: the nearest is drawn and can change (no lock).
SPS plug endpoint is the undeformed native tip; close detection is not
strictly tip-only. Original RKS avatars cannot see this strand in return.
Applying settings creates new assets; old Applied folders can be deleted
once no avatar references them. One mouth per avatar. No Quest support,
facial expressions or world-fixed mode.
