# Sound TODO

Sound problems noticed in playtests, collected for a later sound pass (like `visual-todo.md` for looks and `balance-todo.md` for numbers). New sounds follow `sound-workflow.md`.

## Ascensions

| Ascension | Change | Where |
|---|---|---|
| **Carpet Bomber** | The bombs have no explosion sound, or one too quiet to hear (fourth playtest). They should probably play the Mortar's explosion (vanilla), maybe a little lighter and varied in pitch so a carpet of bombs doesn't sound like one shell repeated. | `Ascensions/CarpetBomber.cs` (bomb impact) |
| **Earlier ascensions** | Go over the ascensions built before the sound workflow existed and check their sounds in game: missing ones, too quiet, or a vanilla sound that doesn't fit. They have no folder under `sounds/ascensions/`: **Strike Fighter**, **Carpet Bomber**, **War Blimp** (Radar), **Repeater** (Ballista), **Sealed Fate**, **Firing Line**, **Dead Man's Land**. The others (from Springald on) were made with SfxTool; give them a listen too where `ascension-plan.md` still says "not listened to yet". | `Ascensions/`, `sounds/ascensions/`, `docs/ascension-plan.md` (sound column) |

## Monsters

| Monster | Change | Where |
|---|---|---|
| **Bearers** (Goblin Architect, Treasure Troll, Treasure Turtle, Arcane Thief) | No sounds of their own yet: the drop landing (a chest's heavy wooden thud with a jingle of coins; the blueprint's paper flutter), the thief's stun when his shield breaks (an arcane crack and a dazed whirl), maybe the troll's footsteps and the turtle's shell scrape. Death plays vanilla's coin sound. | `Waves/BearerCreature.cs` (`FallingDrop.Land`, `Stun`) |
