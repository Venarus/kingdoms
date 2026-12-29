// Sun, sky and image-based light presets shared by both preview pages.
import * as THREE from 'three';

export const PRESETS = {
  day: { sun: [0.62, 0.72, 0.48], sunColor: 0xfff0d8, sunPower: 3.3, zenith: 0x5f8dc4, horizon: 0xd6e0e6, ground: 0x857f63, sky: 1.25, fog: 0xb9cad6, exposure: 1 },
  evening: { sun: [-0.86, 0.3, 0.42], sunColor: 0xffb273, sunPower: 3.6, zenith: 0x5c74a0, horizon: 0xf0c49c, ground: 0x75634e, sky: 1.05, fog: 0xd8b59a, exposure: 1.02 },
  overcast: { sun: [0.3, 0.9, 0.3], sunColor: 0xe9eef2, sunPower: 1.3, zenith: 0x8c9aa6, horizon: 0xc9d0d4, ground: 0x65645a, sky: 1.3, fog: 0xbfc7cb, exposure: 1 },
  night: { sun: [-0.4, 0.7, -0.5], sunColor: 0x9db8e8, sunPower: 0.75, zenith: 0x0b1426, horizon: 0x24324d, ground: 0x14161a, sky: 0.7, fog: 0x1a2436, exposure: 1.15 },
};

function skyDome({ zenith, horizon, ground, sun, sunColor }, sunDisc) {
  const material = new THREE.ShaderMaterial({
    side: THREE.BackSide,
    depthWrite: false,
    uniforms: {
      zenith: { value: new THREE.Color(zenith) },
      horizon: { value: new THREE.Color(horizon) },
      ground: { value: new THREE.Color(ground) },
      sunColor: { value: new THREE.Color(sunColor) },
      sun: { value: new THREE.Vector3(...sun).normalize() },
      disc: { value: sunDisc ? 1 : 0 },
    },
    vertexShader: 'varying vec3 d; void main() { d = position; gl_Position = projectionMatrix * modelViewMatrix * vec4(position, 1.0); }',
    fragmentShader: `
      varying vec3 d;
      uniform vec3 zenith, horizon, ground, sunColor, sun;
      uniform float disc;
      void main() {
        vec3 n = normalize(d);
        vec3 c = n.y > 0.0 ? mix(horizon, zenith, pow(n.y, 0.55)) : mix(horizon, ground, smoothstep(0.0, 0.18, -n.y));
        float s = max(dot(n, sun), 0.0);
        c += sunColor * (pow(s, 12.0) * 0.22 + disc * smoothstep(0.9994, 0.9998, s) * 8.0);
        gl_FragColor = vec4(c, 1.0);
        #include <tonemapping_fragment>
        #include <colorspace_fragment>
      }`,
  });
  return new THREE.Mesh(new THREE.SphereGeometry(900, 32, 20), material);
}

export class Lighting {
  constructor(renderer, scene, { shadowSpan = 40, shadowSize = 4096 } = {}) {
    this.renderer = renderer;
    this.scene = scene;
    this.pmrem = new THREE.PMREMGenerator(renderer);
    this.sun = new THREE.DirectionalLight();
    this.sun.castShadow = true;
    this.sun.shadow.mapSize.set(shadowSize, shadowSize);
    this.sun.shadow.bias = -0.0002;
    this.sun.shadow.normalBias = 0.05;
    this.setShadowSpan(shadowSpan);
    this.center = new THREE.Vector3();
    scene.add(this.sun, this.sun.target);
    this.fog = false;
  }

  setShadowSpan(span) {
    if (this.span === span) return;
    this.span = span;
    const { camera } = this.sun.shadow;
    camera.left = -span;
    camera.right = span;
    camera.top = span;
    camera.bottom = -span;
    camera.near = 1;
    camera.far = span * 6 + 120;
    camera.updateProjectionMatrix();
  }

  apply(name) {
    const preset = PRESETS[name];
    this.preset = preset;
    this.dome?.removeFromParent();
    this.dome = skyDome(preset, true);
    this.dome.renderOrder = -1;
    this.scene.add(this.dome);
    const envScene = new THREE.Scene();
    envScene.add(skyDome(preset, false));
    const toneMapping = this.renderer.toneMapping;
    this.renderer.toneMapping = THREE.NoToneMapping;
    this.environment?.dispose();
    this.environment = this.pmrem.fromScene(envScene, 0, 1, 1000);
    this.renderer.toneMapping = toneMapping;
    this.scene.environment = this.environment.texture;
    this.scene.environmentIntensity = preset.sky;
    this.sun.color.set(preset.sunColor);
    this.sun.intensity = preset.sunPower;
    this.renderer.toneMappingExposure = preset.exposure;
    if (this.fog) this.scene.fog = new THREE.Fog(preset.fog, 170, 520);
    this.follow(this.center);
  }

  // Keeps the shadow map centred on what the camera looks at, snapped to texels.
  follow(center) {
    this.center.copy(center);
    const texel = (this.span * 2) / this.sun.shadow.mapSize.x;
    const snapped = new THREE.Vector3(...['x', 'y', 'z'].map((k) => Math.round(center[k] / texel) * texel));
    const direction = new THREE.Vector3(...this.preset.sun).normalize();
    this.sun.target.position.copy(snapped);
    this.sun.position.copy(snapped).addScaledVector(direction, this.span * 3 + 40);
    this.sun.target.updateMatrixWorld();
  }
}
