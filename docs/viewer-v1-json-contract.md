# LH Viewer v1 JSON Contract

This document fixes the legacy mobile viewer JSON contract used by `LHM_260212`.
The editor export mode `LhSceneExportBuilder.ExportMode.LegacyExact` writes this
contract, and the viewer reads the same shape through `JsonUtility.FromJson<RoomData>()`.

## Scope

Viewer v1 JSON is a runtime reconstruction contract, not an editor work-state
contract. It should contain only the data needed for the viewer to rebuild the
space and support viewer workflows such as room lookup, minimap framing, object
selection, and defect context.

Editor-only state such as wall handles, split-point flags, manual selection UI
state, undo metadata, and editor refresh state stays in `.lhscene` work-state
files.

## Root

The root object must contain:

- `startPoint`: viewer character start position.
- `wallData`: non-empty list of walls.
- `roomData`: non-empty list of rooms.

The legacy viewer v1 JSON must not require a `version` field. The editor may
have newer internal schemas, but `LegacyExact` output preserves the unversioned
viewer v1 shape.

## Wall Data

Each `wallData[]` item must contain:

- `name`: wall object name.
- `id`: positive integer used by `roomData[].walls`. Ids are unique: the viewer links a room to the first
  wall with a matching id. Legacy export takes the last run of digits in the wall's name ("wall07" gives 7)
  and moves a repeated or missing number to the lowest free id; the validator rejects repeated ids.
- `texture`: wall material code. Empty values are interpreted by the viewer as
  its default material.
- `position`, `angle`, `scale`: wall root transform in the legacy viewer
  coordinate semantics.
- `segments`: non-empty list of wall segments.

Each segment must contain:

- `position`, `angle`, `scale`: local segment transform. `position.x` and
  `scale.x` are fractions of the wall root `scale.x` (the wall length), so the
  segments of one wall cover exactly `-0.5..0.5`. Exports before 2026-12 used
  wall length minus wall thickness as the unit, which the viewer drew as wider
  openings and solid segments reaching about half a thickness past each wall
  end; those files still load and look as they did.
- `hasInterior`: true when the segment carries a door or window.
- `door`: present when a door exists.
- `window`: present when a window exists.

If `door.isExist` or `window.isExist` is true, its `code`, `position`, `angle`,
and `scale` fields are required. Parametric openings may also include
`parametricProfileKey`, `authoredSize`, `width`, `height`, `depth`, and
`bottomY`.

## Room Data

Each `roomData[]` item must contain:

- `name`: viewer room name.
- `code`: mobile room code. This is required by viewer defect context.
- `position`, `angle`, `scale`: room transform.
- `walls`: non-empty list of wall ids. Every id must exist in `wallData`.
- `floor`: floor surface.
- `ceil`: ceiling surface.
- `furnish`: list of furniture. Use an empty list when the room has none.

Each item may also contain:

- `baseboard`: the room's baseboard moldings as one surface. Optional: the first
  viewer release ignores it, and JSON exported before baseboards existed has no
  such field, so a viewer must treat a missing `baseboard`, a `meshType` of 0, or
  an empty `mesh.vertices` list as "no baseboard" rather than as an error.
  When present, `meshType` is 1, `position` and `angle` are zero, `scale` is one,
  and `mesh` holds the boards with vertices relative to the room `position`,
  already standing on the exported floor (`y` 0.01 in legacy output). `texture`
  is empty: the viewer picks the baseboard material.
- `threshold`: an entrance's threshold stones (a flat strip along its open
  boundary with other rooms) and a bathroom's door sills (a 20 mm box across
  the wall under each of its doors) as one surface, shaped exactly like
  `baseboard` and optional in the same way: a missing field, `meshType` 0 or an
  empty mesh means none. Only entrance and bathroom rooms carry a mesh.
  `texture` is empty: the viewer picks the stone material.
- `wallFinish`: the room's own finish on its side of the walls (tiles in a
  bathroom, paint on a balcony): upright faces 2 mm in front of the wall faces,
  from the wall bottom to the wall top, with doors and windows cut out. Shaped
  and optional like `baseboard`; only rooms whose type has a finish carry a
  mesh. `texture` is the wall material code to draw it with, and the UVs already
  carry the editor's wall tiling (0.01 per unit) for the material's own tiling.

Surface data must contain `position`, `angle`, `scale`, `meshType`, `mesh`, and
`texture`. If `meshType` is non-zero, `mesh.vertices`, `mesh.triangles`,
`mesh.normals`, and `mesh.uvs` must be present and internally consistent.

## Furniture And Defects

Each furniture item must contain:

- `code`: viewer prefab/material lookup code.
- `position`, `angle`, `scale`: transform relative to the room.
- `defects`: list of defect tuples. Use an empty list when there are no defects.

Each defect tuple must contain:

- `mntnCd`
- `locCd`
- `mtrlCd`

## Compatibility Rules

- DTO classes may have different C# names in the editor and viewer. The stable
  contract is the JSON field shape.
- `JsonUtility` ignores unknown fields and silently defaults missing fields, so
  export validation must catch required-field and geometry problems before the
  JSON reaches the viewer.
- New fields are added as optional fields beside the existing ones (as
  `roomData[].baseboard` was), never by changing or removing an existing field.
- The viewer moves wall ends it finds within 55% of the thinnest wall of each
  other to their average, and turns walls within 1 degree of an axis onto it.
  Viewer builds from 2026-12 on leave an end that stands on another wall's
  body (a T joint) where it is, and give every wall end, joined or not, a cap
  of at least half its thickness, as the editor draws it. Floors and baseboards are exported where the editor drew them, so legacy
  validation warns about every wall end the viewer would move more than 5 mm.
- Layer names, not layer indices, should be used in tests. The editor and viewer
  can assign different numeric indices to the same named layer.
