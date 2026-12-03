// Loads the published wasm core in Node and reads the editor's golden work states through it, so a broken or
// over-trimmed build fails here rather than in the browser.
import { readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';

const appRoot = join(dirname(fileURLToPath(import.meta.url)), '..');
const goldenDir = join(appRoot, '..', '..', 'Assets', 'Tests', 'Editor', 'Fixtures', 'Golden');
const dotnetJs = join(appRoot, 'public', 'lhcore', '_framework', 'dotnet.js');

const expectations = [
  { file: 'synthetic-current.lhscene', walls: 7, rooms: 2, furniture: 2, openings: 4 },
  { file: 'real-0805.lhscene', walls: 42, rooms: 12, furniture: 7, openings: 16 },
];

const { dotnet } = await import(pathToFileURL(dotnetJs).href);
const runtime = await dotnet.create();
const exports = await runtime.getAssemblyExports(runtime.getConfig().mainAssemblyName);
const core = exports.LH.Web.Interop.LhCoreExports;

console.log(`core ${core.CoreVersion()}`);
let failed = false;
for (const expected of expectations) {
  const result = JSON.parse(core.LoadPlan(readFileSync(join(goldenDir, expected.file), 'utf8')));
  const plan = result.plan;
  const actual = result.ok
    ? {
        walls: plan.walls.length,
        rooms: plan.rooms.length,
        furniture: plan.furniture.length,
        openings: plan.walls.reduce((sum, wall) => sum + wall.openings.length, 0),
      }
    : null;
  const ok = actual !== null && Object.keys(actual).every((key) => actual[key] === expected[key]);
  console.log(`${ok ? 'ok  ' : 'FAIL'} ${expected.file} ${result.ok ? JSON.stringify(actual) : result.error}`);
  failed ||= !ok;
}

for (const expected of expectations) {
  const text = readFileSync(join(goldenDir, expected.file), 'utf8');
  for (const mode of ['legacy', 'extended']) {
    const result = JSON.parse(core.ExportScene(text, mode));
    let ok = result.ok;
    let detail = result.ok ? `${result.json.length} chars` : `${result.error} ${result.errors.join(' ')}`;
    if (ok) {
      const scene = JSON.parse(result.json);
      const walls = scene.wallData;
      ok = Array.isArray(walls) && walls.length === expected.walls;
      detail += `, ${Array.isArray(walls) ? walls.length : 0} walls`;
    }

    console.log(`${ok ? 'ok  ' : 'FAIL'} export ${mode} ${expected.file} ${detail}`);
    failed ||= !ok;
  }
}

const broken = JSON.parse(core.LoadPlan('{ not json'));
console.log(`${broken.ok ? 'FAIL' : 'ok  '} unreadable text is reported: ${broken.error}`);
failed ||= broken.ok;

// Editing: draw two walls end to end, drag their shared vertex, save, and open the saved text again.
{
  JSON.parse(core.EditNew());
  JSON.parse(core.EditAddWall(0, 0, 10, 0));
  const drawn = JSON.parse(core.EditAddWall(10, 0, 10, 10));
  const shared = drawn.ok ? drawn.plan.handles.find((handle) => handle.point.x === 10 && handle.point.y === 0) : null;
  let ok = drawn.ok && drawn.plan.handles.length === 3 && shared !== undefined;
  if (ok) {
    JSON.parse(core.EditBeginDrag(shared.vertexId));
    JSON.parse(core.EditDrag(12, 1, 0));
    const released = JSON.parse(core.EditEndDrag());
    ok = released.ok && released.plan.walls[1].segments[0].start.x === 12;
  }

  const saved = JSON.parse(core.EditSave());
  const reopened = saved.ok ? JSON.parse(core.EditOpen(saved.text)) : { ok: false, error: saved.error };
  ok &&= reopened.ok && reopened.plan.walls.length === 2 && reopened.plan.handles.length === 3;
  console.log(`${ok ? 'ok  ' : 'FAIL'} edit: draw, drag, save and reopen ${reopened.ok ? '' : reopened.error}`);
  failed ||= !ok;
}

// Doors and windows: add the first catalog door to a wall, widen it, flip it, save, and open the saved text again.
{
  const types = JSON.parse(core.EditOpeningTypes());
  const door = types.ok ? types.openingTypes.find((type) => type.type === 'Door') : undefined;
  JSON.parse(core.EditNew());
  JSON.parse(core.EditAddWall(0, 0, 40, 0));
  JSON.parse(core.EditSelect(0));
  const added = door ? JSON.parse(core.EditAddOpening('Door', door.key)) : { ok: false, error: 'no door in the catalog' };
  let ok = added.ok && added.plan.selectedOpening === 0 && added.plan.walls[0].openings.length === 1;
  if (ok) {
    const widened = JSON.parse(core.EditSetOpeningWidth(1000));
    const flipped = JSON.parse(core.EditFlipOpening());
    ok = widened.ok && flipped.ok && flipped.plan.walls[0].openings[0].isFlipped;
  }

  const saved = JSON.parse(core.EditSave());
  const reopened = saved.ok ? JSON.parse(core.EditOpen(saved.text)) : { ok: false, error: saved.error };
  ok &&= reopened.ok && reopened.plan.walls[0].openings.length === 1 && reopened.plan.walls[0].openings[0].facingMode === 'Flipped';
  console.log(`${ok ? 'ok  ' : 'FAIL'} edit: add a door, widen and flip it, save and reopen ${added.ok ? '' : added.error}`);
  failed ||= !ok;
}

// Split points: split a wall, slide the split point along it, save, and open the saved text again.
{
  JSON.parse(core.EditNew());
  JSON.parse(core.EditAddWall(0, 0, 20, 0));
  const split = JSON.parse(core.EditSplitWall(0, 8, 3));
  const handle = split.ok ? split.plan.handles.find((candidate) => candidate.isSplitPoint) : undefined;
  let ok = split.ok && split.plan.walls.length === 2 && handle !== undefined && Math.abs(handle.point.x - 8) < 1e-4;
  if (ok) {
    JSON.parse(core.EditBeginDrag(handle.vertexId));
    const dragged = JSON.parse(core.EditDrag(12, 5, 0));
    JSON.parse(core.EditEndDrag());
    ok = dragged.ok && Math.abs(dragged.point.x - 12) < 1e-4 && Math.abs(dragged.point.y) < 1e-4;
  }

  const saved = JSON.parse(core.EditSave());
  const reopened = saved.ok ? JSON.parse(core.EditOpen(saved.text)) : { ok: false, error: saved.error };
  ok &&= reopened.ok && reopened.plan.walls.length === 2 && reopened.plan.handles.some((candidate) => candidate.isSplitPoint);
  console.log(`${ok ? 'ok  ' : 'FAIL'} edit: split a wall, drag the split point, save and reopen ${split.ok ? '' : split.error}`);
  failed ||= !ok;
}

// Rooms: draw a room, name it and give it a type, save, and open the saved text again.
{
  JSON.parse(core.EditNew());
  const added = JSON.parse(core.EditAddRoom('[0,0,30,0,30,30,0,30]'));
  const types = JSON.parse(core.EditRoomTypes());
  let ok = added.ok && added.plan.selectedRoom === 0 && types.ok && types.roomTypes.length > 0;
  if (ok) {
    const named = JSON.parse(core.EditSetRoomMetadata('거실', '', '', '', ''));
    const typed = JSON.parse(core.EditSetRoomType(types.roomTypes[0]));
    ok = named.ok && typed.ok && typed.plan.rooms[0].name === '거실' && typed.plan.rooms[0].roomTypeKey === types.roomTypes[0];
  }

  const saved = JSON.parse(core.EditSave());
  const reopened = saved.ok ? JSON.parse(core.EditOpen(saved.text)) : { ok: false, error: saved.error };
  ok &&= reopened.ok && reopened.plan.rooms.length === 1 && reopened.plan.rooms[0].name === '거실';
  console.log(`${ok ? 'ok  ' : 'FAIL'} edit: draw a room, name and type it, save and reopen ${added.ok ? '' : added.error}`);
  failed ||= !ok;
}

// Furniture: draw a room, place the first catalog piece in it, turn it, save, and open the saved text again.
{
  JSON.parse(core.EditNew());
  JSON.parse(core.EditAddRoom('[0,0,300,0,300,300,0,300]'));
  const items = JSON.parse(core.EditFurnitureItems());
  const item = items.ok ? items.furnitureItems[0] : undefined;
  let ok = item !== undefined;
  if (ok) {
    JSON.parse(core.EditBeginFurniturePlacement(item.code, item.location));
    const preview = JSON.parse(core.EditPreviewFurniture(150, 150));
    JSON.parse(core.EditRotateFurniture(1));
    const placed = JSON.parse(core.EditCommitFurniture());
    ok = preview.ok && preview.valid && placed.ok && placed.plan.furniture.length === 1 && placed.plan.furniture[0].rotationY === 15;
  }

  const saved = JSON.parse(core.EditSave());
  const reopened = saved.ok ? JSON.parse(core.EditOpen(saved.text)) : { ok: false, error: saved.error };
  ok &&= reopened.ok && reopened.plan.furniture.length === 1;
  console.log(`${ok ? 'ok  ' : 'FAIL'} edit: place and turn a piece of furniture, save and reopen ${item ? '' : 'no catalog furniture'}`);
  failed ||= !ok;
}

// Defects: tick the first wall entry for a piece before placing it, place it, save, and open the saved text again.
{
  JSON.parse(core.EditNew());
  JSON.parse(core.EditAddRoom('[0,0,300,0,300,300,0,300]'));
  const items = JSON.parse(core.EditFurnitureItems());
  const item = items.ok ? items.furnitureItems[0] : undefined;
  const located = item ? JSON.parse(core.EditSetPendingFurnitureLocation(item.code, '2')) : { ok: false, defectOptions: [] };
  const option = located.ok ? located.defectOptions[0] : undefined;
  let ok = option !== undefined;
  if (ok) {
    const ticked = JSON.parse(core.EditSetFurnitureDefect(item.code, option.materialCode, true));
    JSON.parse(core.EditBeginFurniturePlacement(item.code, '2'));
    JSON.parse(core.EditPreviewFurniture(150, 150));
    const placed = JSON.parse(core.EditCommitFurniture());
    ok = ticked.ok && placed.ok && placed.plan.furniture[0].defectCount > 0;
  }

  const saved = JSON.parse(core.EditSave());
  const reopened = saved.ok ? JSON.parse(core.EditOpen(saved.text)) : { ok: false, error: saved.error };
  ok &&= reopened.ok && reopened.plan.furniture.length === 1 && reopened.plan.furniture[0].defectCount > 0;
  console.log(`${ok ? 'ok  ' : 'FAIL'} edit: tick a defect before placing, save and reopen ${option ? '' : 'no defect codes in the snapshot'}`);
  failed ||= !ok;
}

// Room walls: draw four walls and a room inside them, find the walls around it, switch one baseboard off, save, and
// open the saved text again.
{
  JSON.parse(core.EditNew());
  JSON.parse(core.EditAddWall(0, 0, 30, 0));
  JSON.parse(core.EditAddWall(30, 0, 30, 30));
  JSON.parse(core.EditAddWall(30, 30, 0, 30));
  JSON.parse(core.EditAddWall(0, 30, 0, 0));
  JSON.parse(core.EditAddRoom('[0,0,30,0,30,30,0,30]'));
  const found = JSON.parse(core.EditFindRoomPerimeterWalls());
  const off = found.ok ? JSON.parse(core.EditSetRoomWallBaseboard(found.plan.roomWallIndices[0], false)) : { ok: false };
  let ok = found.ok && found.plan.roomWallIndices.length === 4 && off.ok && off.plan.roomBaseboardWallIndices.length === 3;

  const saved = JSON.parse(core.EditSave());
  const reopened = saved.ok ? JSON.parse(core.EditOpen(saved.text)) : { ok: false, error: saved.error };
  const reselected = reopened.ok ? JSON.parse(core.EditSelectRoom(0)) : { ok: false };
  ok &&= reselected.ok && reselected.plan.roomWallIndices.length === 4 && reselected.plan.roomBaseboardWallIndices.length === 3;
  console.log(`${ok ? 'ok  ' : 'FAIL'} edit: find a room's walls, switch a baseboard off, save and reopen ${found.ok ? '' : found.error}`);
  failed ||= !ok;
}

// Straightening: draw a wall half a degree off the axis, straighten it, save, and open the saved text again.
{
  JSON.parse(core.EditNew());
  JSON.parse(core.EditAddWall(0, 0, 30, 0.3));
  const straightened = JSON.parse(core.EditStraightenWalls());
  const segment = straightened.ok ? straightened.plan.walls[0].segments[0] : null;
  let ok = segment !== null && Math.abs(segment.start.y - segment.end.y) < 1e-4 && straightened.message.length > 0;

  const saved = JSON.parse(core.EditSave());
  const reopened = saved.ok ? JSON.parse(core.EditOpen(saved.text)) : { ok: false, error: saved.error };
  const reopenedSegment = reopened.ok ? reopened.plan.walls[0].segments[0] : null;
  ok &&= reopenedSegment !== null && Math.abs(reopenedSegment.start.y - reopenedSegment.end.y) < 1e-4;
  console.log(`${ok ? 'ok  ' : 'FAIL'} edit: straighten a leaning wall, save and reopen ${straightened.ok ? '' : straightened.error}`);
  failed ||= !ok;
}

// Textures: paint a wall with the last catalog wall material, save, and open the saved text again.
{
  const textures = JSON.parse(core.EditSurfaceTextures());
  const walls = textures.ok ? textures.surfaceTextures.filter((texture) => texture.category === 'Wall') : [];
  const code = walls.length > 0 ? walls[walls.length - 1].code : '';
  JSON.parse(core.EditNew());
  JSON.parse(core.EditAddWall(0, 0, 30, 0));
  JSON.parse(core.EditSelect(0));
  const painted = code ? JSON.parse(core.EditSetWallTexture(code)) : { ok: false, error: 'no wall materials in the catalog' };
  let ok = painted.ok && painted.plan.walls[0].textureCode === code;

  const saved = JSON.parse(core.EditSave());
  const reopened = saved.ok ? JSON.parse(core.EditOpen(saved.text)) : { ok: false, error: saved.error };
  ok &&= reopened.ok && reopened.plan.walls[0].textureCode === code;
  console.log(`${ok ? 'ok  ' : 'FAIL'} edit: paint a wall, save and reopen ${painted.ok ? '' : painted.error}`);
  failed ||= !ok;
}

// DWG/DXF import: read each fixture drawing as bytes, list its layers, import the wall layer, save, and reopen.
// The trimmed build must keep ACadSharp's reflection working.
for (const name of ['walls.dxf', 'walls.dwg']) {
  JSON.parse(core.EditNew());
  const bytes = new Uint8Array(readFileSync(join(appRoot, 'scripts', 'fixtures', name)));
  const opened = JSON.parse(core.EditCadOpen(bytes, name.slice(name.lastIndexOf('.'))));
  const ticked = opened.ok ? opened.cadLayers.filter((layer) => layer.ticked).map((layer) => layer.name) : [];
  const imported = opened.ok ? JSON.parse(core.EditCadImport(0.01, JSON.stringify(ticked))) : { ok: false, error: opened.error };
  let ok = imported.ok && imported.plan.walls.length === 4;

  const saved = JSON.parse(core.EditSave());
  const reopened = saved.ok ? JSON.parse(core.EditOpen(saved.text)) : { ok: false, error: saved.error };
  ok &&= reopened.ok && reopened.plan.walls.length === 4;
  console.log(`${ok ? 'ok  ' : 'FAIL'} edit: import ${name}, save and reopen ${imported.ok ? '' : imported.error}`);
  failed ||= !ok;
}

// Drawing overlay: solve a calibration of two picked pixels 500 px apart standing for 3 m.
{
  const solved = JSON.parse(core.EditSolveOverlay(1000, 500, 100, 250, 600, 250, 3000, 0));
  const ok = solved.ok && Math.abs(solved.overlay.unitPerPixel - 0.06) < 1e-6 && Math.abs(solved.overlay.centerX) < 1e-4;
  console.log(`${ok ? 'ok  ' : 'FAIL'} overlay: solve a two-point calibration ${solved.ok ? '' : solved.error}`);
  failed ||= !ok;
}

process.exit(failed ? 1 : 0);
