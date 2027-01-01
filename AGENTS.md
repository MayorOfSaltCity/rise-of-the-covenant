# Covenant agent instructions

## Unity development

- Paul performs Unity compilation, Editor verification, Play Mode, Edit Mode and unit testing himself on his local installation.
- Do not launch the Unity Editor, run Unity compilation or Unity Play Mode / Edit Mode / unit tests, or trigger Unity test workflows. Do not add Unity tests as a substitute for implementation.
- Do not discuss or volunteer Unity test, compile, play-test or verification status in routine replies, including statements that testing was not performed or reminders that Paul must test it. Only address a particular error or testing matter if Paul asks about it.
- Inspect the existing source and use the project's established APIs and architecture. Report what changed, how to use it, and the branch or commit when relevant. Never claim an unperformed test passed.
- Preserve existing authored world geometry, terrain data and import pipelines unless Paul explicitly requests changes to them. Do not implement exploratory design changes until Paul confirms the scope.
# Agent instructions

- Never use an executing environment for this repository. Do not execute code, shell commands, scripts, builds, or tests.
- Perform repository operations through GitHub directly, including branch comparisons, file edits, pull requests and merges.
- Report merge conflicts and unverified build or test status; do not claim execution or validation occurred.

## Local asset library

- Read `docs/asset-index.md` before making asset-dependent changes. The Markdown inventories record local asset paths, sizes and original blob IDs; they do not supply Unity GUIDs or serialized contents.
- Keep asset payloads local and preserve original `.meta` files. Do not reintroduce indexed assets into GitHub or generate replacement worlds to fill their absence.
