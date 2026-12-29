// Strategy camera: pan (WASD, arrows, screen edge), rotate (Q/E, middle drag), zoom (wheel).
// Same rules as Kingdoms.Presentation.RtsCameraRig in the game project.
import * as THREE from 'three';

export class IsoCamera {
  constructor(camera, element, { bounds = 96, minDistance = 16, maxDistance = 210, groundAt = () => 0 } = {}) {
    Object.assign(this, { camera, element, bounds, minDistance, maxDistance, groundAt });
    this.goal = { x: 0, z: 0, yaw: Math.PI / 4, distance: 90 };
    this.now = { ...this.goal };
    this.ground = 0;
    this.keys = new Set();
    this.pointer = null;
    this.edge = 14;
    this.edgeScroll = true;
    window.addEventListener('keydown', (e) => { if (!e.repeat) this.keys.add(e.code); });
    window.addEventListener('keyup', (e) => this.keys.delete(e.code));
    window.addEventListener('blur', () => this.keys.clear());
    document.addEventListener('mouseleave', () => { this.pointer = null; });
    window.addEventListener('mousemove', (e) => {
      this.pointer = [e.clientX, e.clientY];
      if (this.dragging) this.goal.yaw -= e.movementX * 0.005;
    });
    element.addEventListener('mousedown', (e) => { if (e.button === 1) { this.dragging = true; e.preventDefault(); } });
    window.addEventListener('mouseup', () => { this.dragging = false; });
    element.addEventListener('wheel', (e) => {
      e.preventDefault();
      this.goal.distance = THREE.MathUtils.clamp(this.goal.distance * Math.exp(e.deltaY * 0.0011), minDistance, maxDistance);
    }, { passive: false });
  }

  set(values) {
    Object.assign(this.goal, values);
    this.now = { ...this.goal };
    this.ground = this.groundAt(this.now.x, this.now.z);
  }

  // Low and close: 32 degrees. High overview: 50 degrees.
  static pitchFor(distance, min, max) {
    const t = Math.log(distance / min) / Math.log(max / min);
    return THREE.MathUtils.degToRad(THREE.MathUtils.lerp(32, 50, THREE.MathUtils.clamp(t, 0, 1)));
  }

  update(dt) {
    const { keys, goal, now } = this;
    let right = 0;
    let forward = 0;
    if (keys.has('KeyD') || keys.has('ArrowRight')) right += 1;
    if (keys.has('KeyA') || keys.has('ArrowLeft')) right -= 1;
    if (keys.has('KeyW') || keys.has('ArrowUp')) forward += 1;
    if (keys.has('KeyS') || keys.has('ArrowDown')) forward -= 1;
    if (this.edgeScroll && this.pointer && !this.dragging && document.hasFocus()) {
      const [px, py] = this.pointer;
      if (px <= this.edge) right -= 1;
      if (px >= window.innerWidth - this.edge) right += 1;
      if (py <= this.edge) forward += 1;
      if (py >= window.innerHeight - this.edge) forward -= 1;
    }
    if (keys.has('KeyQ')) goal.yaw -= 1.5 * dt;
    if (keys.has('KeyE')) goal.yaw += 1.5 * dt;
    const size = Math.hypot(right, forward);
    if (size > 0) {
      const speed = (goal.distance * 0.85 * dt) / Math.max(size, 1);
      goal.x += (right * Math.cos(goal.yaw) - forward * Math.sin(goal.yaw)) * speed;
      goal.z += (-right * Math.sin(goal.yaw) - forward * Math.cos(goal.yaw)) * speed;
    }
    goal.x = THREE.MathUtils.clamp(goal.x, -this.bounds, this.bounds);
    goal.z = THREE.MathUtils.clamp(goal.z, -this.bounds, this.bounds);
    const k = 1 - Math.exp(-dt * 9);
    for (const key of ['x', 'z', 'yaw', 'distance']) now[key] += (goal[key] - now[key]) * k;
    this.ground += (this.groundAt(now.x, now.z) - this.ground) * (1 - Math.exp(-dt * 4));
    this.place();
  }

  place() {
    const { now, camera } = this;
    const pitch = IsoCamera.pitchFor(now.distance, this.minDistance, this.maxDistance);
    const flat = Math.cos(pitch) * now.distance;
    const y = this.ground + 2;
    camera.position.set(now.x + Math.sin(now.yaw) * flat, y + Math.sin(pitch) * now.distance, now.z + Math.cos(now.yaw) * flat);
    camera.lookAt(now.x, y, now.z);
  }
}
