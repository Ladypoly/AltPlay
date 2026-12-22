# BEACH

A beach for [Altspace](https://1e224f.worldspace.host) with water and sand that react to you: shallow-water simulation, digging, sand castles, surfing, volleyball, slings to other islands, a shark, and a water fight.

![BEACH](Art/Poster/BEACH_poster_16x9.png)

## Open it

1. Install Git LFS, then clone this repository (`Art/TropicalHuts.blend` is stored in LFS).
2. Open the folder with Unity **6000.3.21f1**, build target Android.
3. Open `Assets/QuestWater/BeachWorld.unity`.

## Where things are

| Folder | What |
|---|---|
| `Assets/QuestWater/Editor` | Builds the whole world: meshes, colliders, Visual Scripting graphs |
| `Assets/QuestWater/Shaders` | Water and sand simulation, looks |
| `Assets/QuestWater/World` | What the editor code made |
| `Art` | Blender file, geometry-node generators, sounds, poster |

The world contains no C# at runtime. Everything runs as Visual Scripting graphs and shaders.

## Left out

These files are used by the world but are not in this repository, because their licences are not confirmed. Without them the matching objects are missing and the world cannot be rebuilt from the editor code:

- `Props/Shark.*`, `Props/Tentacle.*`, `Props/Cocktail*`, `Props/Firewood.fbx`, `Props/Ukulele.*`, and the meshes and animation made from them
- `Sounds/Gull 1.wav` to `Gull 3.wav`

## Credits

Water simulation ported from [Swash](https://github.com/Zicore/swash) by Zicore, MIT licence: `Assets/QuestWater/LICENSE-Swash.txt`.
