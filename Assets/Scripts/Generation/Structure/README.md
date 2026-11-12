# Fixed structures

The world reserves structure bounds before generating chunks. `StructurePass` writes the slice intersecting each chunk after terrain, caves, and surface passes. A template cell can keep existing terrain, clear it, or replace it with a complete `BlockData` value. Thus empty rooms must use **Clear** or **Replace with Air**; **Keep** preserves terrain.

Open **Tools > RandomMap > Structure Painter**, then select **Create sample castle and dungeon**. The command creates `Assets/Resources/Structures/Castle.asset` and `Dungeon.asset` if they do not exist. Select an asset in the painter and edit its grid. If no asset exists, the runtime uses the same fixed sample layouts from `StructureTemplateLibrary`.

Placement uses the template anchor, dimensions, seed, world bounds, distance from world origin, and collision clearance. Castle is surface anchored. Dungeon is anchored at block Y = -180 in the current sample configuration. Structure placements and player block edits are saved separately under `Application.persistentDataPath`, keyed by world seed. A saved structure manifest keeps positions stable when a world reloads.

Changing a template's dimensions after a world has been saved does not resize the placements already recorded in that world's manifest. Create a new world seed for a new layout, or migrate the saved manifest deliberately.
