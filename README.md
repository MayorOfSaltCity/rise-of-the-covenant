# Rise of the Covenant

An original narrative RPG about Iren, a recordkeeper whose discovery sparks a revolution and forces the new order to confront the same abuses it resisted.

## Unity prototype

Target editor: Unity 6000.7.1f1 (Unity 6.7 LTS). Open this repository as a project in Unity Hub.
After import, choose **Tools > Rise of the Covenant > Open or Create Prototype Scene**, then press Play.
The scene is generated from checked-in C# code; it uses original primitive placeholders, not purchased assets.

| Input | Action |
| --- | --- |
| WASD | Camera-relative movement |
| Left Shift | Run |
| Space | Jump on foot |
| E | Interact / leave conversation |
| 1 / 2 | Decide how to treat evidence when speaking to an NPC |
| M | Mount / dismount nearby ground mount |
| F | Melee strike, facing a hostile |
| R | Restart following defeat |

This greybox implements direct movement with a provisional third-person follow camera, two patrolling NPCs with divergent beliefs and remembered decisions, evidence discovery, a cave jumping route, a strictly ground-based ride, and shared real-time encounters in the settlement and wilderness. Public combat increments a disturbance counter; the legal/guard response is not yet designed. NPC memory is limited to the current play session.

## Validation status

Source is committed for review. Import, compilation, scene creation, play mode, collision tuning and acceptance tests still require the Unity editor. No Unity editor was available during implementation.

See [prototype acceptance checks](docs/Prototype.md).
