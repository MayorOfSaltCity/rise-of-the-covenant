# rise-of-the-covenant

## World and population

Open the project with Unity 6000.0.85f2. The world scene is
`Assets/Scenes/GameWorld.unity`. The project-owned assets and their Unity
`.meta` files are versioned; locally imported third-party assets are not.

For a fresh checkout, import UMA 2.14f6 and the licensed Fantasy Garment for
UMA package into `Assets/UMA` and `Assets/FantasyGarment` respectively before
opening the world scene. The population scripts require UMA to compile. Then
run **Covenant > World > Populate** to rebuild the population and register
the garment assets with UMA. The population is generated in Play mode near
the main camera. Synty Sidekick and Standard Assets are also local imports and
are not required by the population generator.