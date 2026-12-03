import { useEffect, useRef } from 'react';
import * as THREE from 'three';
import { OrbitControls } from 'three/examples/jsm/controls/OrbitControls.js';
import { GLTFLoader } from 'three/examples/jsm/loaders/GLTFLoader.js';
import { RoomEnvironment } from 'three/examples/jsm/environments/RoomEnvironment.js';
import type { FloorPlan, PlanFinish, PlanFurniture, PlanOpening, PlanPartMaterial, PlanPoint, PlanSurfaceTexture } from './types';

interface View3DProps {
  plan: FloorPlan;
  // The catalog's wall, floor and ceiling materials, for the walls' and floors' pictures.
  textures: PlanSurfaceTexture[];
  // Ceilings, baseboards, threshold stones and door sills, and wall finishes, as the export makes them.
  finishes: PlanFinish[];
}

// The plan in 3D: walls split around their doors and windows (with the wall below and above each opening) in their
// wall material, doors and windows as their catalog models, room floors in their floor material with the room
// finishes (ceilings seen only from below, so looking down from above is not blocked), and furniture as its catalog
// model (GLB exported from the prefab), or as its catalog box stood up on its floor outline when it has none. World units as the editor's (1 = 100 mm); Unity's left-handed X, Y, Z show as three.js X, Y, -Z so the plan
// is not mirrored. Drag turns, right-drag pans, the wheel zooms. Light comes from the sky, a sun that casts soft
// shadows over the whole plan (walls, doors and windows, furniture and baseboards cast them; see-through parts and
// ceilings do not), and a soft room environment that metal and glass reflect.
export function View3D({ plan, textures, finishes }: View3DProps) {
  const hostRef = useRef<HTMLDivElement>(null);
  const viewRef = useRef<{ renderer: THREE.WebGLRenderer; camera: THREE.PerspectiveCamera; controls: OrbitControls; scene: THREE.Scene; sun: THREE.DirectionalLight; render(): void; refresh(): void } | null>(null);
  const contentRef = useRef<THREE.Group | null>(null);
  const framedRef = useRef(false);

  useEffect(() => {
    const host = hostRef.current;
    if (!host) {
      return;
    }

    const renderer = new THREE.WebGLRenderer({ antialias: true });
    renderer.setPixelRatio(window.devicePixelRatio || 1);
    renderer.shadowMap.enabled = true;
    renderer.shadowMap.type = THREE.PCFSoftShadowMap;
    // The sun and the plan stand still while the camera turns, so the shadows are drawn again only when the content
    // changes or a model or picture arrives (refresh), not on every turn.
    renderer.shadowMap.autoUpdate = false;
    host.appendChild(renderer.domElement);
    const scene = new THREE.Scene();
    scene.background = new THREE.Color(Colors.background);
    const environment = new THREE.PMREMGenerator(renderer);
    const environmentMap = environment.fromScene(new RoomEnvironment(), 0.04).texture;
    environment.dispose();
    scene.environment = environmentMap;
    scene.environmentIntensity = Lighting.environment;
    scene.add(new THREE.HemisphereLight(0xffffff, 0x8a8a80, Lighting.sky));
    const sun = new THREE.DirectionalLight(0xfff6e8, Lighting.sun);
    sun.castShadow = true;
    sun.shadow.mapSize.set(Lighting.shadowMapSize, Lighting.shadowMapSize);
    sun.shadow.bias = -0.0005;
    sun.shadow.normalBias = 0.05;
    scene.add(sun);
    scene.add(sun.target);
    const camera = new THREE.PerspectiveCamera(45, 1, 0.5, 10000);
    const controls = new OrbitControls(camera, renderer.domElement);
    const render = () => renderer.render(scene, camera);
    const refresh = () => {
      renderer.shadowMap.needsUpdate = true;
      render();
    };
    controls.addEventListener('change', render);
    viewRef.current = { renderer, camera, controls, scene, sun, render, refresh };

    const resize = () => {
      const width = Math.max(1, host.clientWidth);
      const height = Math.max(1, host.clientHeight);
      renderer.setSize(width, height);
      camera.aspect = width / height;
      camera.updateProjectionMatrix();
      render();
    };
    const observer = new ResizeObserver(resize);
    observer.observe(host);
    resize();

    return () => {
      observer.disconnect();
      controls.dispose();
      disposeGroup(contentRef.current);
      contentRef.current = null;
      environmentMap.dispose();
      renderer.dispose();
      host.removeChild(renderer.domElement);
      viewRef.current = null;
      framedRef.current = false;
    };
  }, []);

  useEffect(() => {
    const view = viewRef.current;
    if (!view) {
      return;
    }

    if (contentRef.current) {
      view.scene.remove(contentRef.current);
      disposeGroup(contentRef.current);
    }

    const content = buildScene(plan, textures, finishes, view.refresh);
    applyShadows(content);
    view.scene.add(content);
    fitSun(view.sun, content);
    contentRef.current = content;
    if (!framedRef.current) {
      frame(view.camera, view.controls, content);
      framedRef.current = true;
    }

    view.refresh();
  }, [plan, textures, finishes]);

  return (
    <div className="view-3d" ref={hostRef}>
      <p className="view-3d-hint">끌어서 돌리기, 오른쪽 끌기로 이동, 휠로 확대. 모델이 없는 문·창은 판으로, 가구는 상자로 보입니다.</p>
    </div>
  );
}

const Colors = {
  background: 0xf4f4f2,
  wall: 0xe8e4dc,
  wallEdge: 0xd8d2c6,
  selectedWall: 0xffb070,
  door: 0x8a5a2b,
  window: 0x8fc3ea,
  floor: 0xc9b89a,
  ceiling: 0xf2f2ef,
  furniture: 0xc0392b,
};

const Lighting = {
  sky: 2.4,
  sun: 1.8,
  environment: 0.25,
  shadowMapSize: 2048,
  // Where the sun stands, seen from the plan's centre (three.js axes: up is Y).
  sunDirection: new THREE.Vector3(0.6, 1, 0.35).normalize(),
};

// Casting and receiving shadows: every mesh receives them; see-through ones, and those marked (floors and
// ceilings, which would otherwise darken every room under a sun from above), cast none. Models call this as they
// load.
function applyShadows(object: THREE.Object3D) {
  object.traverse((child) => {
    if (child instanceof THREE.Mesh) {
      const materials: THREE.Material[] = Array.isArray(child.material) ? child.material : [child.material];
      child.receiveShadow = true;
      child.castShadow = !child.userData.castsNoShadow && materials.every((material) => !material.transparent);
    }
  });
}

// Points the sun at the plan's centre from far enough away, with its shadow box just covering the plan.
function fitSun(sun: THREE.DirectionalLight, content: THREE.Group) {
  const box = new THREE.Box3().setFromObject(content);
  if (box.isEmpty()) {
    return;
  }

  const center = box.getCenter(new THREE.Vector3());
  const radius = Math.max(box.getSize(new THREE.Vector3()).length() * 0.5, 10);
  sun.target.position.copy(center);
  sun.position.copy(center).addScaledVector(Lighting.sunDirection, radius * 2);
  const shadowCamera = sun.shadow.camera;
  shadowCamera.left = -radius;
  shadowCamera.right = radius;
  shadowCamera.top = radius;
  shadowCamera.bottom = -radius;
  shadowCamera.near = radius * 0.5;
  shadowCamera.far = radius * 3.5;
  shadowCamera.updateProjectionMatrix();
  sun.target.updateMatrixWorld();
}

// The floors' height, as the editor shows them (RoomVisualizer.FloorWorldY) and the export writes them; baseboards and
// thresholds stand on it.
const FloorLift = 0.1;
// The editor's baseboard and threshold stone colours (BaseboardManager), in sRGB.
const BaseboardColor = [0.95, 0.95, 0.93];
const ThresholdColor = [0.86, 0.85, 0.82];
// The editor lays wall and floor pictures out at 0.01 texture units per world unit; the material's tiling repeats
// the picture that many times within one texture unit.
const TextureUnitsPerWorldUnit = 0.01;

function buildScene(plan: FloorPlan, textures: PlanSurfaceTexture[], finishes: PlanFinish[], render: () => void): THREE.Group {
  const group = new THREE.Group();
  const surfaces = new SurfaceMaterials(textures, render);
  const edgeMaterial = new THREE.MeshLambertMaterial({ color: Colors.wallEdge });
  const doorMaterial = new THREE.MeshLambertMaterial({ color: Colors.door, transparent: true, opacity: 0.55 });
  const windowMaterial = new THREE.MeshLambertMaterial({ color: Colors.window, transparent: true, opacity: 0.35 });
  const furnitureMaterial = new THREE.MeshLambertMaterial({ color: Colors.furniture, transparent: true, opacity: 0.8 });

  plan.walls.forEach((wall, wallIndex) => {
    const faceMaterial = surfaces.get('Wall', wall.textureCode, wallIndex === plan.selectedWall ? Colors.selectedWall : Colors.wall);
    const bottom = wall.bottomY;
    const top = wall.bottomY + wall.height;
    const origin = wall.segments.length > 0 ? wall.segments[0].start : null;
    const piece = (start: PlanPoint, end: PlanPoint, from: number, to: number) => {
      if (origin) {
        group.add(wallPiece(start, end, origin, wall.thickness, from, to, faceMaterial, edgeMaterial));
      }
    };

    for (const segment of wall.segments) {
      if (!segment.isOpeningSpan) {
        piece(segment.start, segment.end, bottom, top);
        continue;
      }

      const opening = wall.openings[segment.openingIndex];
      if (!opening) {
        continue;
      }

      const openingTop = Math.min(top, opening.bottomY + opening.height);
      if (opening.bottomY > bottom + 1e-3) {
        piece(segment.start, segment.end, bottom, opening.bottomY);
      }

      if (openingTop < top - 1e-3) {
        piece(segment.start, segment.end, openingTop, top);
      }

      if (opening.model && opening.modelMatrix.length === 16) {
        addOpeningModel(group, opening, render);
      } else {
        const panel = Math.max(0.05, Math.min(wall.thickness, opening.depth || 0.3));
        addPrism(group, strip(segment.start, segment.end, panel), opening.bottomY, openingTop, opening.type === 'Door' ? doorMaterial : windowMaterial);
      }
    }
  });

  for (const room of plan.rooms) {
    if (room.outline.length >= 3) {
      const shape = new THREE.Shape(room.outline.map((point) => new THREE.Vector2(point.x, point.y)));
      const floor = new THREE.Mesh(new THREE.ShapeGeometry(shape), surfaces.get('Floor', room.floorTextureCode, Colors.floor, true));
      floor.rotation.x = -Math.PI / 2;
      floor.position.y = FloorLift;
      floor.userData.castsNoShadow = true;
      group.add(floor);
    }
  }

  addFinishes(group, finishes, surfaces);

  for (const piece of plan.furniture) {
    if (piece.model) {
      addModel(group, piece, render);
    } else if (piece.footprint.length >= 3 && piece.topY > piece.bottomY) {
      addPrism(group, piece.footprint, piece.bottomY, piece.topY, furnitureMaterial);
    }
  }

  return group;
}

// Wall and floor materials by code, with the code-less surfaces showing the editor's default of their category. A
// material without a picture (or before it loads) shows the fallback colour.
class SurfaceMaterials {
  private readonly materials = new Map<string, THREE.Material>();

  constructor(
    private readonly textures: PlanSurfaceTexture[],
    private readonly render: () => void,
  ) {}

  get(category: PlanSurfaceTexture['category'], code: string, fallback: number, doubleSided = false): THREE.Material {
    const entry =
      this.textures.find((texture) => texture.category === category && texture.code === code.trim()) ??
      (code.trim() ? undefined : this.textures.find((texture) => texture.category === category && texture.isDefault));
    const key = `${category}/${entry?.code ?? ''}/${fallback}/${doubleSided}`;
    let material = this.materials.get(key);
    if (!material) {
      const side = doubleSided ? THREE.DoubleSide : THREE.FrontSide;
      if (entry?.texture) {
        material = new THREE.MeshLambertMaterial({ color: fallback === Colors.selectedWall ? fallback : 0xffffff, side, map: surfaceTexture(entry, this.render) });
      } else {
        material = new THREE.MeshLambertMaterial({ color: fallback, side });
      }

      this.materials.set(key, material);
    }

    return material;
  }
}

// The room finishes, seen through the Z mirror (z negated, triangles wound the other way so their fronts stay).
// Ceilings take their ceiling material laid out like the floors and show only from below; wall finishes take their
// wall material (their UVs are in the editor's texture units, the shared textures repeat per world unit).
function addFinishes(group: THREE.Group, finishes: PlanFinish[], surfaces: SurfaceMaterials) {
  const baseboard = new THREE.MeshLambertMaterial({ color: new THREE.Color().setRGB(BaseboardColor[0], BaseboardColor[1], BaseboardColor[2], THREE.SRGBColorSpace) });
  const threshold = new THREE.MeshLambertMaterial({ color: new THREE.Color().setRGB(ThresholdColor[0], ThresholdColor[1], ThresholdColor[2], THREE.SRGBColorSpace) });
  for (const finish of finishes) {
    const count = finish.positions.length / 3;
    if (count < 3 || finish.triangles.length < 3) {
      continue;
    }

    const positions = new Float32Array(count * 3);
    const uvs = new Float32Array(count * 2);
    for (let i = 0; i < count; i++) {
      const x = finish.positions[i * 3];
      const z = finish.positions[i * 3 + 2];
      positions[i * 3] = x;
      positions[i * 3 + 1] = finish.positions[i * 3 + 1];
      positions[i * 3 + 2] = -z;
      if (finish.kind === 'ceiling') {
        uvs[i * 2] = x;
        uvs[i * 2 + 1] = z;
      } else {
        uvs[i * 2] = (finish.uvs[i * 2] ?? 0) / TextureUnitsPerWorldUnit;
        uvs[i * 2 + 1] = (finish.uvs[i * 2 + 1] ?? 0) / TextureUnitsPerWorldUnit;
      }
    }

    const indices: number[] = [];
    for (let t = 0; t + 2 < finish.triangles.length; t += 3) {
      indices.push(finish.triangles[t], finish.triangles[t + 2], finish.triangles[t + 1]);
    }

    const geometry = new THREE.BufferGeometry();
    geometry.setAttribute('position', new THREE.BufferAttribute(positions, 3));
    geometry.setAttribute('uv', new THREE.BufferAttribute(uvs, 2));
    geometry.setIndex(indices);
    geometry.computeVertexNormals();

    let material: THREE.Material;
    switch (finish.kind) {
      case 'ceiling':
        material = ceilingMaterial(surfaces, finish.textureCode, facesUp(positions, indices));
        break;
      case 'wallFinish':
        material = surfaces.get('Wall', finish.textureCode, Colors.wall);
        break;
      case 'threshold':
        material = threshold;
        break;
      default:
        material = baseboard;
        break;
    }

    const mesh = new THREE.Mesh(geometry, material);
    mesh.userData.castsNoShadow = finish.kind === 'ceiling';
    group.add(mesh);
  }
}

// The ceiling material showing on the side that faces down.
function ceilingMaterial(surfaces: SurfaceMaterials, code: string, frontFacesUp: boolean): THREE.Material {
  const shared = surfaces.get('Ceiling', code, Colors.ceiling) as THREE.MeshLambertMaterial;
  const material = shared.clone();
  material.side = frontFacesUp ? THREE.BackSide : THREE.FrontSide;
  return material;
}

function facesUp(positions: Float32Array, indices: number[]): boolean {
  const corner = (index: number) => new THREE.Vector3(positions[index * 3], positions[index * 3 + 1], positions[index * 3 + 2]);
  for (let t = 0; t + 2 < indices.length; t += 3) {
    const a = corner(indices[t]);
    const normal = new THREE.Vector3().subVectors(corner(indices[t + 1]), a).cross(new THREE.Vector3().subVectors(corner(indices[t + 2]), a));
    if (normal.lengthSq() > 1e-12) {
      return normal.y > 0;
    }
  }

  return true;
}

const textureCache = new Map<string, THREE.Texture>();

// One repeating texture per catalog material, kept for the page's life (materials using it come and go).
function surfaceTexture(entry: PlanSurfaceTexture, render: () => void): THREE.Texture {
  const key = `${entry.category}/${entry.code}`;
  let texture = textureCache.get(key);
  if (!texture) {
    texture = new THREE.TextureLoader().load(entry.texture, render);
    texture.wrapS = THREE.RepeatWrapping;
    texture.wrapT = THREE.RepeatWrapping;
    texture.colorSpace = THREE.SRGBColorSpace;
    texture.repeat.set((entry.tilingX || 1) * TextureUnitsPerWorldUnit, (entry.tilingY || 1) * TextureUnitsPerWorldUnit);
    textureCache.set(key, texture);
  }

  return texture;
}

const modelCache = new Map<string, Promise<THREE.Group>>();

function loadModel(url: string): Promise<THREE.Group> {
  let loading = modelCache.get(url);
  if (!loading) {
    loading = new GLTFLoader().loadAsync(url).then((gltf) => {
      gltf.scene.traverse((object) => {
        object.userData.cached = true;
      });
      return gltf.scene;
    });
    modelCache.set(url, loading);
  }

  return loading;
}

// A door or window as the editor places it (OpeningModelPose): the prefab root at the given Unity world matrix and,
// for a parametric model, every part posed, with copied louver blades and railing bars cloned from their source
// node. Unity matrices and transforms are seen through the Z mirror (z negated, quaternion x and y negated).
function addOpeningModel(group: THREE.Group, opening: PlanOpening, render: () => void) {
  const holder = new THREE.Group();
  const m = opening.modelMatrix;
  const mirrored = m.map((value, index) => ((index % 4 === 2) !== (Math.floor(index / 4) === 2) ? -value : value));
  holder.matrixAutoUpdate = false;
  holder.matrix.fromArray(mirrored);
  group.add(holder);
  loadModel(opening.model)
    .then((model) => {
      const instance = model.clone(true);
      if (opening.modelParts.length > 0) {
        const nodes = new Map<string, THREE.Object3D>();
        for (const child of [...instance.children]) {
          nodes.set(child.name, child);
        }

        for (const part of opening.modelParts) {
          const source = nodes.get(part.source);
          if (!source) {
            continue;
          }

          const node = part.name === part.source ? source : source.clone(true);
          if (node !== source) {
            node.name = part.name;
            instance.add(node);
          }

          node.position.set(part.position.x, part.position.y, -part.position.z);
          const [x, y, z, w] = part.rotation;
          node.quaternion.set(-x, -y, z, w);
          node.scale.set(part.scale.x, part.scale.y, part.scale.z);
          node.visible = part.active;
          if (part.material) {
            const material = partMaterial(part.material);
            node.traverse((object) => {
              if (object instanceof THREE.Mesh) {
                object.material = material;
              }
            });
          }
        }
      }

      applyShadows(instance);
      holder.add(instance);
      render();
    })
    .catch(() => {
      // A missing or broken model leaves the opening empty; the plan still shows it.
    });
}

const partMaterials = new Map<string, THREE.MeshStandardMaterial>();

// A door or window profile's part paint, made once per page and shared like the models. See-through parts blend
// without writing depth, as the editor's transparent profile materials do.
function partMaterial(paint: PlanPartMaterial): THREE.MeshStandardMaterial {
  let material = partMaterials.get(paint.name);
  if (!material) {
    const [r, g, b, a] = paint.color;
    material = new THREE.MeshStandardMaterial({
      color: new THREE.Color().setRGB(r, g, b, THREE.SRGBColorSpace),
      metalness: paint.metallic,
      roughness: 1 - paint.smoothness,
      transparent: paint.transparent,
      opacity: paint.transparent ? a : 1,
      depthWrite: !paint.transparent,
    });
    partMaterials.set(paint.name, material);
  }

  return material;
}

// Loads the piece's GLB once per page and places a copy with the piece's world transform. The model is in the
// prefab root's space with Z already turned; Unity's Euler angles (applied Z, X, Y) become three.js YXZ angles with
// X and Y negated, which is the same turn seen through the Z mirror.
function addModel(group: THREE.Group, piece: PlanFurniture, render: () => void) {
  const loading = loadModel(piece.model);
  const holder = new THREE.Group();
  const p = piece.worldPosition;
  const e = piece.eulerAngles;
  holder.position.set(p.x, p.y, -p.z);
  holder.rotation.copy(new THREE.Euler(THREE.MathUtils.degToRad(-e.x), THREE.MathUtils.degToRad(-e.y), THREE.MathUtils.degToRad(e.z), 'YXZ'));
  holder.scale.set(piece.scale.x, piece.scale.y, piece.scale.z);
  group.add(holder);
  loading
    .then((model) => {
      const instance = model.clone(true);
      applyShadows(instance);
      holder.add(instance);
      render();
    })
    .catch(() => {
      // A missing or broken model leaves the place empty; the plan still shows the piece.
    });
}

// One stretch of a wall from start to end (plan coordinates) between bottom and top: both faces in the wall's
// material with the picture laid out along the wall from origin and up from the floor, the ends and top in a plain
// colour.
function wallPiece(start: PlanPoint, end: PlanPoint, origin: PlanPoint, thickness: number, bottom: number, top: number, face: THREE.Material, edge: THREE.Material): THREE.Mesh {
  const corners = strip(start, end, thickness);
  const geometry = new THREE.BufferGeometry();
  if (corners.length < 4 || top - bottom < 1e-4) {
    return new THREE.Mesh(geometry, face);
  }

  const dx = end.x - start.x;
  const dy = end.y - start.y;
  const length = Math.hypot(dx, dy);
  const along = (start.x - origin.x) * (dx / length) + (start.y - origin.y) * (dy / length);
  const positions: number[] = [];
  const uvs: number[] = [];
  const quad = (a: PlanPoint, b: PlanPoint, uA: number, uB: number, low: number, high: number, vLow: number, vHigh: number) => {
    const points = [
      [a.x, low, -a.y, uA, vLow],
      [b.x, low, -b.y, uB, vLow],
      [b.x, high, -b.y, uB, vHigh],
      [a.x, high, -a.y, uA, vHigh],
    ];
    for (const index of [0, 1, 2, 0, 2, 3]) {
      positions.push(points[index][0], points[index][1], points[index][2]);
      uvs.push(points[index][3], points[index][4]);
    }
  };

  // corners: start + n, end + n, end - n, start - n.
  quad(corners[0], corners[1], along, along + length, bottom, top, bottom, top);
  quad(corners[2], corners[3], along + length, along, bottom, top, bottom, top);
  geometry.addGroup(0, 12, 0);
  quad(corners[1], corners[2], 0, 1, bottom, top, 0, 1);
  quad(corners[3], corners[0], 0, 1, bottom, top, 0, 1);
  for (const [y, order] of [
    [top, [0, 1, 2, 0, 2, 3]],
    [bottom, [0, 2, 1, 0, 3, 2]],
  ] as const) {
    for (const index of order) {
      positions.push(corners[index].x, y, -corners[index].y);
      uvs.push(0, 0);
    }
  }

  geometry.addGroup(12, positions.length / 3 - 12, 1);
  geometry.setAttribute('position', new THREE.Float32BufferAttribute(positions, 3));
  geometry.setAttribute('uv', new THREE.Float32BufferAttribute(uvs, 2));
  geometry.computeVertexNormals();
  const mesh = new THREE.Mesh(geometry, [face, edge]);
  return mesh;
}

// The outline of a wall piece thickness wide along start to end, in plan coordinates.
function strip(start: PlanPoint, end: PlanPoint, thickness: number): PlanPoint[] {
  const dx = end.x - start.x;
  const dy = end.y - start.y;
  const length = Math.hypot(dx, dy);
  if (length < 1e-6) {
    return [];
  }

  const nx = (-dy / length) * thickness * 0.5;
  const ny = (dx / length) * thickness * 0.5;
  return [
    { x: start.x + nx, y: start.y + ny },
    { x: end.x + nx, y: end.y + ny },
    { x: end.x - nx, y: end.y - ny },
    { x: start.x - nx, y: start.y - ny },
  ];
}

// A plan outline stood up from bottom to top. The shape lies in plan x and y; turning it a quarter about X puts plan
// y on three.js -Z (Unity Z) and the extrusion on +Y.
function addPrism(group: THREE.Group, outline: PlanPoint[], bottom: number, top: number, material: THREE.Material) {
  if (outline.length < 3 || top - bottom < 1e-4) {
    return;
  }

  const shape = new THREE.Shape(outline.map((point) => new THREE.Vector2(point.x, point.y)));
  const geometry = new THREE.ExtrudeGeometry(shape, { depth: top - bottom, bevelEnabled: false });
  const mesh = new THREE.Mesh(geometry, material);
  mesh.rotation.x = -Math.PI / 2;
  mesh.position.y = bottom;
  group.add(mesh);
}

// Looks at the content from the south-west, above, far enough to see all of it.
function frame(camera: THREE.PerspectiveCamera, controls: OrbitControls, content: THREE.Group) {
  const box = new THREE.Box3().setFromObject(content);
  if (box.isEmpty()) {
    camera.position.set(60, 80, 60);
    controls.target.set(0, 0, 0);
  } else {
    const center = box.getCenter(new THREE.Vector3());
    const size = box.getSize(new THREE.Vector3());
    const reach = Math.max(size.x, size.z, 30);
    controls.target.copy(center);
    camera.position.set(center.x - reach * 0.6, center.y + reach * 0.9, center.z + reach * 0.9);
  }

  camera.updateProjectionMatrix();
  controls.update();
}

// Frees what this build made; models and wall and floor pictures are cached for the page and stay.
function disposeGroup(group: THREE.Group | null) {
  if (!group) {
    return;
  }

  const materials = new Set<THREE.Material>();
  group.traverse((object) => {
    if (object instanceof THREE.Mesh && !object.userData.cached) {
      object.geometry.dispose();
      const material = object.material;
      (Array.isArray(material) ? material : [material]).forEach((item) => materials.add(item));
    }
  });
  materials.forEach((material) => material.dispose());
}
