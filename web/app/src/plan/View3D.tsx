import { useEffect, useRef } from 'react';
import * as THREE from 'three';
import { OrbitControls } from 'three/examples/jsm/controls/OrbitControls.js';
import type { FloorPlan, PlanPoint } from './types';

interface View3DProps {
  plan: FloorPlan;
}

// Shapes only (stage 1): walls as boxes split around their doors and windows, the parts of a wall above and below
// an opening, doors and windows as see-through panels, room floors, and furniture as its catalog box stood up on its
// floor outline. World units as the editor's (1 = 100 mm); Unity's left-handed X, Y, Z show as three.js X, Y, -Z so
// the plan is not mirrored. Drag turns, right-drag pans, the wheel zooms.
export function View3D({ plan }: View3DProps) {
  const hostRef = useRef<HTMLDivElement>(null);
  const viewRef = useRef<{ renderer: THREE.WebGLRenderer; camera: THREE.PerspectiveCamera; controls: OrbitControls; scene: THREE.Scene } | null>(null);
  const contentRef = useRef<THREE.Group | null>(null);
  const framedRef = useRef(false);

  useEffect(() => {
    const host = hostRef.current;
    if (!host) {
      return;
    }

    const renderer = new THREE.WebGLRenderer({ antialias: true });
    renderer.setPixelRatio(window.devicePixelRatio || 1);
    host.appendChild(renderer.domElement);
    const scene = new THREE.Scene();
    scene.background = new THREE.Color(Colors.background);
    scene.add(new THREE.HemisphereLight(0xffffff, 0x8a8a80, 2.2));
    const sun = new THREE.DirectionalLight(0xffffff, 1.6);
    sun.position.set(0.6, 1, 0.35);
    scene.add(sun);
    const camera = new THREE.PerspectiveCamera(45, 1, 0.5, 5000);
    const controls = new OrbitControls(camera, renderer.domElement);
    controls.enableDamping = false;
    const render = () => renderer.render(scene, camera);
    controls.addEventListener('change', render);
    viewRef.current = { renderer, camera, controls, scene };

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

    const content = buildScene(plan);
    view.scene.add(content);
    contentRef.current = content;
    if (!framedRef.current) {
      frame(view.camera, view.controls, content);
      framedRef.current = true;
    }

    view.renderer.render(view.scene, view.camera);
  }, [plan]);

  return (
    <div className="view-3d" ref={hostRef}>
      <p className="view-3d-hint">끌어서 돌리기, 오른쪽 끌기로 이동, 휠로 확대. 모양만 보는 1단계입니다(재질·실제 모델 없음).</p>
    </div>
  );
}

const Colors = {
  background: 0xf4f4f2,
  wall: 0xe8e4dc,
  selectedWall: 0xe67e22,
  door: 0x8a5a2b,
  window: 0x8fc3ea,
  floor: 0xc9b89a,
  furniture: 0xc0392b,
};

// Lift of the floors off the ground, so walls standing on it do not flicker against them.
const FloorLift = 0.02;

function buildScene(plan: FloorPlan): THREE.Group {
  const group = new THREE.Group();
  const wallMaterial = new THREE.MeshLambertMaterial({ color: Colors.wall });
  const selectedMaterial = new THREE.MeshLambertMaterial({ color: Colors.selectedWall });
  const doorMaterial = new THREE.MeshLambertMaterial({ color: Colors.door, transparent: true, opacity: 0.55 });
  const windowMaterial = new THREE.MeshLambertMaterial({ color: Colors.window, transparent: true, opacity: 0.35 });
  const floorMaterial = new THREE.MeshLambertMaterial({ color: Colors.floor, side: THREE.DoubleSide });
  const furnitureMaterial = new THREE.MeshLambertMaterial({ color: Colors.furniture, transparent: true, opacity: 0.8 });

  plan.walls.forEach((wall, wallIndex) => {
    const material = wallIndex === plan.selectedWall ? selectedMaterial : wallMaterial;
    const bottom = wall.bottomY;
    const top = wall.bottomY + wall.height;
    for (const segment of wall.segments) {
      if (!segment.isOpeningSpan) {
        addPrism(group, strip(segment.start, segment.end, wall.thickness), bottom, top, material);
        continue;
      }

      const opening = wall.openings[segment.openingIndex];
      if (!opening) {
        continue;
      }

      const openingTop = Math.min(top, opening.bottomY + opening.height);
      if (opening.bottomY > bottom + 1e-3) {
        addPrism(group, strip(segment.start, segment.end, wall.thickness), bottom, opening.bottomY, material);
      }

      if (openingTop < top - 1e-3) {
        addPrism(group, strip(segment.start, segment.end, wall.thickness), openingTop, top, material);
      }

      const panel = Math.max(0.05, Math.min(wall.thickness, opening.depth || 0.3));
      addPrism(group, strip(segment.start, segment.end, panel), opening.bottomY, openingTop, opening.type === 'Door' ? doorMaterial : windowMaterial);
    }
  });

  for (const room of plan.rooms) {
    if (room.outline.length >= 3) {
      const shape = new THREE.Shape(room.outline.map((point) => new THREE.Vector2(point.x, point.y)));
      const floor = new THREE.Mesh(new THREE.ShapeGeometry(shape), floorMaterial);
      floor.rotation.x = -Math.PI / 2;
      floor.position.y = FloorLift;
      group.add(floor);
    }
  }

  for (const piece of plan.furniture) {
    if (piece.footprint.length >= 3 && piece.topY > piece.bottomY) {
      addPrism(group, piece.footprint, piece.bottomY, piece.topY, furnitureMaterial);
    }
  }

  return group;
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

  camera.near = 0.5;
  camera.far = 10000;
  camera.updateProjectionMatrix();
  controls.update();
}

function disposeGroup(group: THREE.Group | null) {
  if (!group) {
    return;
  }

  const materials = new Set<THREE.Material>();
  group.traverse((object) => {
    if (object instanceof THREE.Mesh) {
      object.geometry.dispose();
      const material = object.material;
      (Array.isArray(material) ? material : [material]).forEach((item) => materials.add(item));
    }
  });
  materials.forEach((material) => material.dispose());
}
