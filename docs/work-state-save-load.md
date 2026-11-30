# Work State Save/Load

`LhWorkStatePersistenceController` saves the editable LH Editor work state as a JSON-backed `.lhscene` file and loads it by replacing the current editable state.

## Saved State

- Walls and wall editor flags
- Door/window opening placement values, including `facingMode` (0 = Auto: front faces away from the room, 1 = Normal: front on the right of the wall's drawing direction, 2 = Flipped). Files saved before this field existed load as Auto; the schema version stays 1. When the loader merges an opening from a wall drawn the other way, Normal and Flipped are swapped.
- Rooms, room metadata, room surfaces, and wall references
- Room baseboard settings: `baseboardMode` (0 = Auto: follow the room type keywords in `BaseboardSettings`, 1 = ForceOn, 2 = ForceOff) and `baseboardExcludedWallIds`, the walls whose face toward the room gets no baseboard. Excluded ids are saved as logical wall ids (an opening container's id rather than its segments), are remapped like the other wall references when walls merge on load, and ids that no longer resolve to a wall are dropped. Files saved before these fields existed load as Auto with no exclusions; the schema version stays 1. Baseboard geometry itself is not saved; it is rebuilt from rooms and walls.
- Placed furniture resolved by `FurnitureCatalog` item code, export code, or native code

Drawing overlays (image/PDF) and their calibration are not saved. They are treated as reference material: loading a work state clears the current overlay, and the user re-imports and recalibrates the drawing if needed.

## Furniture Room Assignment

Save, load and mobile export use one rule (`FurnitureRoomResolver`): the furniture keeps its current room while its footprint or position is still inside that room's polygon; otherwise it takes the first room in the room list that contains it. On load, the saved `roomName` is treated as the current room. The saved-data normalization (`LhWorkStateRoomUtility`) applies the same priority using the saved position only, because saved furniture has no bounds.

## Scene Wiring

Add `LhWorkStatePersistenceController` to a scene object and assign:

- `Wall Root`
- `Room Manager`
- `Furniture Root`
- `Furniture Catalog`
- Optional save/load buttons

The default path is `WorkStates/lh_work_state.lhscene` under the project root.

## Load Behavior

Loading validates the file before clearing current work. If the file has an unsupported version, invalid wall geometry, invalid room polygons, or unresolved furniture prefabs, the current scene state is left unchanged and the load returns a failed result.
