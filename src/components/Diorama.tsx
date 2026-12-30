import { useEffect, useRef } from 'react';
import * as THREE from 'three';
import type { Era } from '../data/eras';

/**
 * A live, low-poly floating island built entirely from primitives.
 * It is the hero art for every era — no image downloads, no external assets.
 */
export default function Diorama({ era }: { era: Era }) {
  const hostRef = useRef<HTMLDivElement>(null);

  useEffect(() => {
    const host = hostRef.current;
    if (!host) return;
    const lowPower = (navigator.hardwareConcurrency ?? 8) <= 4;
    const renderer = new THREE.WebGLRenderer({ antialias: true, alpha: true, powerPreference: 'high-performance' });
    renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, lowPower ? 1.3 : 1.8));
    renderer.outputColorSpace = THREE.SRGBColorSpace;
    renderer.toneMapping = THREE.ACESFilmicToneMapping;
    renderer.toneMappingExposure = 1.08;
    renderer.shadowMap.enabled = !lowPower;
    renderer.shadowMap.type = THREE.PCFSoftShadowMap;
    renderer.setClearColor(0x000000, 0);
    host.appendChild(renderer.domElement);

    const scene = new THREE.Scene();
    const camera = new THREE.PerspectiveCamera(31, 1, 0.1, 120);
    camera.position.set(10.8, 8.4, 12.8);
    camera.lookAt(0, 0.1, 0);

    const world = new THREE.Group();
    world.rotation.y = -0.22;
    scene.add(world);

    const rng = (() => {
      let a = 4242 + era.id * 977;
      return () => {
        a = (a * 1664525 + 1013904223) >>> 0;
        return a / 4294967296;
      };
    })();

    const mat = (color: string, opts: Partial<THREE.MeshStandardMaterialParameters> = {}) =>
      new THREE.MeshStandardMaterial({ color, roughness: 0.9, flatShading: true, ...opts });

    // Lights
    scene.add(new THREE.HemisphereLight(new THREE.Color(era.skyBottom), new THREE.Color(era.ground2), 1.5));
    const key = new THREE.DirectionalLight(new THREE.Color(era.night ? '#d9dcff' : era.sun), 3.1);
    key.position.set(9, 15, 8);
    if (!lowPower) {
      key.castShadow = true;
      key.shadow.mapSize.set(1024, 1024);
      key.shadow.camera.left = -9;
      key.shadow.camera.right = 9;
      key.shadow.camera.top = 9;
      key.shadow.camera.bottom = -9;
      key.shadow.bias = -0.001;
    }
    scene.add(key);
    const rim = new THREE.DirectionalLight(new THREE.Color(era.accent), 1.6);
    rim.position.set(-9, 4, -7);
    scene.add(rim);

    // Floating island body
    const top = new THREE.Mesh(new THREE.CylinderGeometry(5.25, 5.0, 0.42, 10), mat(era.ground2));
    top.position.y = 0.12;
    top.receiveShadow = true;
    top.castShadow = true;
    world.add(top);
    const grass = new THREE.Mesh(new THREE.CylinderGeometry(4.95, 4.8, 0.22, 10), mat(era.ground));
    grass.position.y = 0.34;
    grass.receiveShadow = true;
    world.add(grass);
    const rockA = new THREE.Mesh(new THREE.CylinderGeometry(4.85, 3.2, 2.0, 9, 1), mat(new THREE.Color(era.ground2).lerp(new THREE.Color('#2a2927'), 0.55).getStyle()));
    rockA.position.y = -1.05;
    rockA.castShadow = true;
    world.add(rockA);
    const rockB = new THREE.Mesh(new THREE.CylinderGeometry(3.2, 0.7, 2.8, 8, 1), mat(new THREE.Color(era.ground2).lerp(new THREE.Color('#1b1c20'), 0.72).getStyle()));
    rockB.position.y = -3.4;
    rockB.castShadow = true;
    world.add(rockB);
    // Hanging rock shards
    for (let i = 0; i < 5; i++) {
      const a = rng() * Math.PI * 2;
      const r = 2.2 + rng() * 1.4;
      const shard = new THREE.Mesh(new THREE.ConeGeometry(0.35 + rng() * 0.3, 1.3 + rng() * 1.5, 5), mat(new THREE.Color(era.ground2).lerp(new THREE.Color('#1c1d22'), 0.62).getStyle()));
      shard.rotation.x = Math.PI;
      shard.position.set(Math.cos(a) * r, -2.7 - rng() * 1.7, Math.sin(a) * r);
      world.add(shard);
    }

    // Pond
    const pond = new THREE.Mesh(new THREE.CircleGeometry(1.3, 20), mat(era.water, { roughness: 0.2, metalness: 0.25, emissive: new THREE.Color(era.water), emissiveIntensity: 0.35 }));
    pond.rotation.x = -Math.PI / 2;
    pond.position.set(2.3, 0.463, 1.75);
    world.add(pond);
    const pondRim = new THREE.Mesh(new THREE.RingGeometry(1.3, 1.48, 28), mat(new THREE.Color(era.ground2).lerp(new THREE.Color('#e4d5aa'), 0.5).getStyle()));
    pondRim.rotation.x = -Math.PI / 2;
    pondRim.position.set(2.3, 0.461, 1.75);
    world.add(pondRim);

    // Central spire
    const spireBase = new THREE.Mesh(new THREE.BoxGeometry(0.95, 1.85, 0.95), mat(new THREE.Color(era.panel).lerp(new THREE.Color(era.accent), 0.22).getStyle(), { roughness: 0.55, metalness: 0.25 }));
    spireBase.position.set(-0.1, 1.37, -0.2);
    spireBase.castShadow = true;
    world.add(spireBase);
    const spireBand = new THREE.Mesh(new THREE.BoxGeometry(1.02, 0.12, 1.02), mat(era.accent, { emissive: new THREE.Color(era.accent), emissiveIntensity: 1.4 }));
    spireBand.position.set(-0.1, 1.8, -0.2);
    world.add(spireBand);
    const crystalMat = mat(era.accent2, { emissive: new THREE.Color(era.accent2), emissiveIntensity: 1.25, roughness: 0.25 });
    const crystal = new THREE.Mesh(new THREE.OctahedronGeometry(0.55, 0), crystalMat);
    crystal.position.set(-0.1, 3.02, -0.2);
    crystal.castShadow = true;
    world.add(crystal);
    const orbitMat = new THREE.MeshStandardMaterial({ color: era.accent, emissive: new THREE.Color(era.accent), emissiveIntensity: 1.6, roughness: 0.3 });
    const orbit = new THREE.Mesh(new THREE.TorusGeometry(0.95, 0.045, 6, 36), orbitMat);
    orbit.position.copy(crystal.position);
    orbit.rotation.x = Math.PI / 2.6;
    world.add(orbit);

    // Tiny houses
    const housePositions: Array<[number, number, number, number]> = [
      [-2.85, 1.1, 0.2, 0.1],
      [2.65, -1.75, 0.2, -0.45],
      [-0.65, -2.75, 0.55, 0.35],
      [3.1, 0.9, 0.42, 0.15],
    ];
    const houseColors = [
      new THREE.Color(era.accent).lerp(new THREE.Color('#f3e9d6'), 0.72).getStyle(),
      new THREE.Color(era.ground2).lerp(new THREE.Color('#caa879'), 0.58).getStyle(),
      new THREE.Color(era.fog).lerp(new THREE.Color('#d9d2c5'), 0.55).getStyle(),
      new THREE.Color(era.accent2).lerp(new THREE.Color('#f3e9d6'), 0.6).getStyle(),
    ];
    housePositions.forEach(([x, z, s, rot], i) => {
      const house = new THREE.Group();
      const body = new THREE.Mesh(new THREE.BoxGeometry(1.2 * s, 0.95 * s, 1.05 * s), mat(houseColors[i % houseColors.length]));
      body.position.y = 0.475 * s;
      body.castShadow = true;
      body.receiveShadow = true;
      house.add(body);
      const roof = new THREE.Mesh(new THREE.ConeGeometry(1.04 * s, 0.68 * s, 4), mat(new THREE.Color(era.accent2).lerp(new THREE.Color(era.panel), 0.42).getStyle()));
      roof.rotation.y = Math.PI / 4;
      roof.position.y = 1.28 * s;
      roof.castShadow = true;
      house.add(roof);
      const glow = new THREE.Mesh(new THREE.BoxGeometry(0.22 * s, 0.24 * s, 0.04), mat(era.night ? era.accent2 : era.accent, { emissive: new THREE.Color(era.night ? era.accent2 : era.accent), emissiveIntensity: era.night ? 2.5 : 0.4 }));
      glow.position.set(0.25 * s, 0.55 * s, 0.54 * s);
      house.add(glow);
      house.position.set(x, 0.45, z);
      house.rotation.y = rot;
      world.add(house);
    });

    // Trees
    const leafMats = [mat(era.foliage), mat(era.foliage2)];
    const trunkMat = mat(new THREE.Color(era.ground2).lerp(new THREE.Color('#6d4b33'), 0.66).getStyle());
    const used: Array<[number, number]> = [];
    let guard = 0;
    while (used.length < 14 && guard < 240) {
      guard += 1;
      const a = rng() * Math.PI * 2;
      const r = 1.5 + rng() * 3.15;
      const x = Math.cos(a) * r;
      const z = Math.sin(a) * r;
      if (Math.hypot(x + 0.1, z + 0.2) < 1.5) continue;
      if (Math.hypot(x - 2.3, z - 1.75) < 1.6) continue;
      if (housePositions.some(([hx, hz]) => Math.hypot(hx - x, hz - z) < 1.05)) continue;
      if (used.some(([ux, uz]) => Math.hypot(ux - x, uz - z) < 0.85)) continue;
      used.push([x, z]);
      const scale = 0.55 + rng() * 0.4;
      const tree = new THREE.Group();
      const trunk = new THREE.Mesh(new THREE.CylinderGeometry(0.09 * scale, 0.14 * scale, 0.75 * scale, 6), trunkMat);
      trunk.position.y = 0.375 * scale;
      trunk.castShadow = true;
      tree.add(trunk);
      if (era.id === 7) {
        for (let k = 0; k < 2; k++) {
          const cone = new THREE.Mesh(new THREE.ConeGeometry((0.55 - k * 0.13) * scale, 0.85 * scale, 6), leafMats[k % 2]);
          cone.position.y = (0.95 + k * 0.58) * scale;
          cone.castShadow = true;
          tree.add(cone);
        }
      } else {
        const crown = new THREE.Mesh(new THREE.IcosahedronGeometry(0.58 * scale, 0), leafMats[Math.floor(rng() * 1.99)]);
        crown.position.y = 1.18 * scale;
        crown.rotation.set(rng(), rng() * 6, rng());
        crown.castShadow = true;
        tree.add(crown);
        if (rng() > 0.3) {
          const crown2 = new THREE.Mesh(new THREE.IcosahedronGeometry(0.36 * scale, 0), leafMats[1]);
          crown2.position.set(0.34 * scale, 1.44 * scale, 0.1 * scale);
          tree.add(crown2);
        }
      }
      tree.position.set(x, 0.45, z);
      world.add(tree);
    }

    // Rocks
    for (let i = 0; i < 4; i++) {
      const a = rng() * Math.PI * 2;
      const r = 3.4 + rng() * 1.0;
      const rock = new THREE.Mesh(new THREE.DodecahedronGeometry(0.26 + rng() * 0.18, 0), mat(new THREE.Color(era.fog).lerp(new THREE.Color(era.ground2), 0.55).getStyle()));
      rock.position.set(Math.cos(a) * r, 0.62, Math.sin(a) * r);
      rock.scale.y = 0.7;
      rock.castShadow = true;
      world.add(rock);
    }

    // Floating storm rings around the diorama
    const stormMatA = new THREE.MeshBasicMaterial({ color: '#c28bff', transparent: true, opacity: 0.55, side: THREE.DoubleSide, depthWrite: false });
    const stormMatB = new THREE.MeshBasicMaterial({ color: era.accent2, transparent: true, opacity: 0.25, side: THREE.DoubleSide, depthWrite: false });
    const ringA = new THREE.Mesh(new THREE.TorusGeometry(6.05, 0.035, 6, 128), stormMatA);
    ringA.rotation.x = Math.PI / 2;
    ringA.position.y = 0.25;
    scene.add(ringA);
    const ringB = new THREE.Mesh(new THREE.TorusGeometry(6.75, 0.025, 6, 128), stormMatB);
    ringB.rotation.x = Math.PI / 2;
    ringB.position.y = -0.55;
    scene.add(ringB);

    // Floating sparkles
    const sparkleCount = lowPower ? 22 : 42;
    const sparklePositions = new Float32Array(sparkleCount * 3);
    const sparkleData: Array<{ x: number; y: number; z: number; speed: number; phase: number }> = [];
    for (let i = 0; i < sparkleCount; i++) {
      const a = rng() * Math.PI * 2;
      const r = 4.5 + rng() * 4.6;
      const y = -1 + rng() * 6.2;
      sparklePositions[i * 3] = Math.cos(a) * r;
      sparklePositions[i * 3 + 1] = y;
      sparklePositions[i * 3 + 2] = Math.sin(a) * r;
      sparkleData.push({ x: Math.cos(a) * r, y, z: Math.sin(a) * r, speed: 0.3 + rng() * 0.5, phase: rng() * 6 });
    }
    const sparkleGeo = new THREE.BufferGeometry();
    sparkleGeo.setAttribute('position', new THREE.BufferAttribute(sparklePositions, 3));
    const sparkles = new THREE.Points(sparkleGeo, new THREE.PointsMaterial({ color: era.accent, size: 0.11, transparent: true, opacity: 0.8, depthWrite: false, blending: THREE.AdditiveBlending }));
    scene.add(sparkles);

    // A tiny airship looping around the island.
    const airship = new THREE.Group();
    const balloon = new THREE.Mesh(new THREE.SphereGeometry(0.62, 12, 8), mat(era.accent, { roughness: 0.45, emissive: new THREE.Color(era.accent), emissiveIntensity: 0.35 }));
    balloon.scale.set(1, 1.15, 1);
    balloon.position.y = 1.75;
    airship.add(balloon);
    const bus = new THREE.Mesh(new THREE.BoxGeometry(1.15, 0.42, 0.48), mat(era.accent2, { roughness: 0.4, metalness: 0.1 }));
    bus.position.y = 0.55;
    airship.add(bus);
    const busTop = new THREE.Mesh(new THREE.BoxGeometry(1.02, 0.12, 0.4), mat('#2b2c36'));
    busTop.position.y = 0.83;
    airship.add(busTop);
    for (const sx of [-0.34, 0.34]) {
      for (const sz of [-0.26, 0.26]) {
        const wheel = new THREE.Mesh(new THREE.CylinderGeometry(0.13, 0.13, 0.1, 10), mat('#202128'));
        wheel.rotation.x = Math.PI / 2;
        wheel.position.set(sx, 0.27, sz);
        airship.add(wheel);
      }
    }
    const ropeMat = new THREE.LineBasicMaterial({ color: '#e8e2d0', transparent: true, opacity: 0.65 });
    for (const sx of [-0.35, 0.35]) {
      const geo = new THREE.BufferGeometry().setFromPoints([new THREE.Vector3(sx, 0.83, 0), new THREE.Vector3(sx * 0.55, 1.25, 0)]);
      airship.add(new THREE.Line(geo, ropeMat));
    }
    airship.scale.setScalar(0.85);
    airship.position.set(6.6, 5.2, 0.5);
    scene.add(airship);

    // Pointer parallax
    let pointerX = 0;
    let pointerY = 0;
    let targetX = 0;
    let targetY = 0;
    const onPointer = (e: PointerEvent) => {
      targetX = (e.clientX / window.innerWidth - 0.5) * 2;
      targetY = (e.clientY / window.innerHeight - 0.5) * 2;
    };
    window.addEventListener('pointermove', onPointer);

    const resize = () => {
      const w = host.clientWidth || 560;
      const h = host.clientHeight || 520;
      renderer.setSize(w, h, false);
      renderer.domElement.style.width = '100%';
      renderer.domElement.style.height = '100%';
      camera.aspect = w / h;
      camera.updateProjectionMatrix();
    };
    resize();
    const ro = new ResizeObserver(resize);
    ro.observe(host);

    let raf = 0;
    let last = performance.now();
    const start = performance.now();
    const render = (now: number) => {
      raf = requestAnimationFrame(render);
      const dt = Math.min(0.05, (now - last) / 1000);
      last = now;
      const t = (now - start) / 1000;
      pointerX += (targetX - pointerX) * Math.min(1, dt * 3);
      pointerY += (targetY - pointerY) * Math.min(1, dt * 3);
      world.position.y = Math.sin(t * 0.85) * 0.16;
      world.rotation.y = -0.26 + pointerX * 0.16 + Math.sin(t * 0.2) * 0.05;
      world.rotation.x = pointerY * 0.04;
      crystal.rotation.y = t * 0.7;
      crystal.position.y = 3.02 + Math.sin(t * 1.6) * 0.08;
      orbit.rotation.z = t * 0.5;
      orbit.position.y = crystal.position.y;
      ringA.rotation.z = t * 0.06;
      ringB.rotation.z = -t * 0.045;
      const a = t * 0.24 + 0.6;
      airship.position.set(Math.cos(a) * 6.9, 5.1 + Math.sin(t * 0.9) * 0.25, Math.sin(a) * 6.9);
      airship.rotation.y = -a + Math.PI / 2;
      for (let i = 0; i < sparkleCount; i++) {
        const s = sparkleData[i];
        sparklePositions[i * 3 + 1] = s.y + Math.sin(t * s.speed + s.phase) * 0.65;
      }
      sparkleGeo.attributes.position.needsUpdate = true;
      camera.position.x = 10.8 + pointerX * 0.65;
      camera.position.y = 8.4 - pointerY * 0.45;
      camera.lookAt(0, 0.15, 0);
      renderer.render(scene, camera);
    };
    raf = requestAnimationFrame(render);

    return () => {
      cancelAnimationFrame(raf);
      ro.disconnect();
      window.removeEventListener('pointermove', onPointer);
      scene.traverse((obj) => {
        const mesh = obj as THREE.Mesh;
        if (mesh.geometry) mesh.geometry.dispose();
        const material = mesh.material as THREE.Material | THREE.Material[] | undefined;
        if (Array.isArray(material)) material.forEach((m) => m.dispose());
        else if (material) material.dispose();
      });
      renderer.dispose();
      if (renderer.domElement.parentElement === host) host.removeChild(renderer.domElement);
    };
  }, [era]);

  return <div ref={hostRef} className="diorama-canvas" aria-hidden="true" />;
}
