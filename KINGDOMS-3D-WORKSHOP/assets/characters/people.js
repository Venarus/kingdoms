// Citizens and soldiers. Every figure is assembled from the same parts with its own proportions,
// clothes, armour, hair and equipment.
import {
  HORSE, HUMAN, backpack, battleaxe, bow, drawHorse, drawPerson, figureClips, shield, spear, sword, tool, trident, warhammer,
} from '../../src/geometry/character.js';

const RIDER = [0, 0.76, 0.02];

function figure(id, name, category, region, { look, stance = 'civil', gear = () => {}, clips, scale = [1, 1, 1], mounted = null, budget }) {
  const human = mounted
    ? HUMAN.map(([bone, parent, p]) => [bone, parent ?? 'body', [p[0] + RIDER[0], p[1] + RIDER[1], p[2] + RIDER[2]]])
    : HUMAN;
  const bones = mounted ? [...HORSE, ...human] : human;
  return {
    id,
    name,
    category,
    region,
    budget: budget ?? (mounted ? [6200, 2600, 1500] : [3400, 1500, 1000]),
    grime: 0,
    figure: {
      bones,
      scale,
      clips: () => figureClips({ stance, clips, bones, mounted: !!mounted }),
      draw(f) {
        if (mounted) {
          drawHorse(f, mounted);
          f.b.skinOffset = RIDER;
          f.b.at({ x: RIDER[0], y: RIDER[1], z: RIDER[2] }, () => {
            drawPerson(f, look);
            gear(f);
          });
          f.b.skinOffset = [0, 0, 0];
          return;
        }
        drawPerson(f, look);
        gear(f);
      },
    },
  };
}

const LINEN = [0.78, 0.7, 0.55];
const civil = ['Idle', 'Walk', 'Work', 'Die'];
const soldier = ['Idle', 'Walk', 'Attack', 'Die'];
const citizen = (id, name, look, options = {}) => figure(id, name, 'character', 'Aurenhold', { look, clips: civil, ...options });

export const citizens = [
  citizen('SM_CHR_Peasant_M_A', 'Peasant', { top: [0.42, 0.32, 0.2], legs: [0.3, 0.27, 0.22], headgear: 'cap', hat: [0.3, 0.33, 0.2], beard: true }),
  citizen('SM_CHR_Peasant_F_A', 'Peasant woman', { top: [0.36, 0.25, 0.32], tabard: null, hem: 0.16, robe: true, build: 0.92, headgear: 'scarf', hat: LINEN, skin: [0.78, 0.56, 0.43], pouch: false, apron: null }, { scale: [0.96, 0.95, 0.96] }),
  citizen('SM_CHR_Farmer_A', 'Farmer', { top: LINEN, legs: [0.34, 0.26, 0.17], headgear: 'straw', shortSleeves: true, chest: [0.38, 0.26, 0.15], hair: [0.42, 0.27, 0.12] }, { stance: 'tool', gear: (f) => tool(f, 'hoe') }),
  citizen('SM_CHR_Smith_A', 'Craftsman', { top: [0.5, 0.42, 0.33], legs: [0.24, 0.2, 0.17], apron: [0.36, 0.22, 0.12], shortSleeves: true, beard: true, hair: [0.12, 0.09, 0.07], build: 1.1, bracers: true }, { stance: 'tool', gear: (f) => tool(f, 'hammer') }),
  citizen('SM_CHR_Woodcutter_A', 'Woodcutter', { top: [0.2, 0.3, 0.17], legs: [0.27, 0.2, 0.14], chest: [0.3, 0.19, 0.11], beard: true, hair: [0.45, 0.2, 0.08], headgear: 'cap', hat: [0.32, 0.2, 0.12], build: 1.06 }, { stance: 'tool', gear: (f) => tool(f, 'axe') }),
  citizen('SM_CHR_Miner_A', 'Miner', { top: [0.33, 0.31, 0.29], legs: [0.2, 0.18, 0.16], headgear: 'hood', hat: [0.26, 0.23, 0.2], skin: [0.6, 0.43, 0.33], bracers: true }, { stance: 'tool', gear: (f) => tool(f, 'pick') }),
  citizen('SM_CHR_Carrier_A', 'Carrier', { top: [0.52, 0.36, 0.18], legs: [0.28, 0.25, 0.22], headgear: 'cap', hat: [0.5, 0.42, 0.28], hair: [0.3, 0.2, 0.12] }, { gear: (f) => backpack(f) }),
  citizen('SM_CHR_Noble_A', 'Noble', { top: [0.4, 0.05, 0.09], hem: 0.2, robe: true, belt: [0.65, 0.48, 0.18], cape: [0.12, 0.1, 0.2], headgear: 'band', beard: true, hair: [0.55, 0.52, 0.48], pouch: false }),
];

// ---- armies ------------------------------------------------------------------
const PEOPLES = {
  AUR: { region: 'Aurenhold', main: [0.5, 0.06, 0.065], second: LINEN, helm: 'nasal', trim: 'M_Gold', shield: 'round', horse: [0.33, 0.2, 0.12], hair: [0.3, 0.19, 0.1] },
  VAR: { region: 'Varkhen', main: [0.13, 0.2, 0.31], second: [0.42, 0.4, 0.38], helm: 'dome', trim: 'M_Iron', shield: 'round', cape: [0.36, 0.31, 0.26], horse: [0.16, 0.13, 0.11], hair: [0.62, 0.45, 0.22], beard: true },
  THA: { region: 'Thalmor', main: [0.05, 0.32, 0.35], second: [0.82, 0.8, 0.74], helm: 'kettle', trim: 'M_Gold', shield: 'tower', horse: [0.62, 0.52, 0.4], hair: [0.14, 0.1, 0.07], skin: [0.62, 0.42, 0.3] },
  ELD: { region: 'Eldraeth', main: [0.13, 0.28, 0.12], second: [0.55, 0.56, 0.42], helm: 'nasal', trim: 'M_Gold', shield: 'kite', cape: [0.2, 0.3, 0.16], horse: [0.7, 0.67, 0.62], hair: [0.72, 0.6, 0.36], scale: [0.95, 1.07, 0.95], metal: [0.86, 0.95, 0.88], skin: [0.8, 0.62, 0.5] },
  DRA: { region: 'Drakhmar', main: [0.36, 0.17, 0.06], second: [0.24, 0.21, 0.19], helm: 'dome', trim: 'M_Gold', shield: 'tower', horse: [0.24, 0.19, 0.15], hair: [0.5, 0.2, 0.07], beard: true, build: 1.22, scale: [1.12, 0.79, 1.12], metal: [0.95, 0.78, 0.55] },
};

function army(code) {
  const p = PEOPLES[code];
  const base = { hair: p.hair, beard: p.beard, skin: p.skin, build: p.build ?? 1, metal: p.metal, trim: p.trim, emblem: true, pouch: false, legs: p.second.map((c) => c * 0.55) };
  const unit = (kind, name, options) => figure(`SM_${code}_Unit_${kind}`, `${p.region} ${name}`, 'character', p.region, { clips: soldier, scale: p.scale, ...options });
  return [
    unit('Infantry', 'infantry', {
      stance: 'sword',
      look: { ...base, top: p.second, armour: 'mail', tabard: p.main, headgear: p.helm },
      gear: (f) => {
        sword(f);
        shield(f, { shape: p.shield, color: p.main, trim: p.trim });
      },
    }),
    unit('Heavy', 'heavy infantry', {
      stance: 'sword',
      look: { ...base, build: base.build * 1.08, top: p.second, armour: 'plate', tabard: p.main, headgear: code === 'DRA' || code === 'VAR' ? p.helm : 'great', plume: p.main, cape: p.cape },
      gear: (f) => {
        sword(f, { long: 0.92 });
        shield(f, { shape: 'kite', color: p.main, trim: p.trim, size: 0.42 });
      },
    }),
    unit('Spearman', 'spearman', {
      stance: 'spear',
      look: { ...base, top: p.main, chest: [0.32, 0.21, 0.13], headgear: code === 'AUR' ? 'kettle' : p.helm, bracers: true },
      gear: (f) => {
        spear(f);
        shield(f, { shape: code === 'AUR' ? 'kite' : p.shield, color: p.second, trim: 'M_Iron', size: 0.38 });
      },
    }),
    unit('Archer', 'archer', {
      stance: 'bow',
      look: { ...base, top: p.second, chest: p.main, headgear: code === 'ELD' ? 'long' : 'hood', hat: p.main, bracers: true, cape: code === 'ELD' ? p.cape : null },
      gear: (f) => bow(f),
    }),
    unit('Cavalry', 'horseman', {
      stance: 'sword',
      look: { ...base, top: p.second, armour: 'mail', tabard: p.main, headgear: p.helm, cape: p.cape ?? p.main },
      mounted: { coat: p.horse, cloth: p.main },
      gear: (f) => {
        sword(f, { long: 0.9 });
        shield(f, { shape: 'kite', color: p.main, trim: p.trim, size: 0.4 });
      },
    }),
  ];
}

// The elite company that only this people can raise.
const ELITE = {
  AUR: {
    name: 'Knights of the Oath',
    stance: 'spear',
    look: { armour: 'plate', tabard: [0.62, 0.5, 0.16], headgear: 'great', plume: [0.75, 0.62, 0.2], cape: [0.5, 0.06, 0.065], build: 1.1 },
    mounted: { coat: [0.78, 0.75, 0.7], mane: [0.55, 0.5, 0.44], cloth: [0.5, 0.06, 0.065] },
    gear: (f) => {
      spear(f, { length: 2.75 });
      shield(f, { shape: 'kite', color: [0.62, 0.5, 0.16], trim: 'M_Gold', size: 0.42 });
    },
  },
  VAR: {
    name: 'Wolfborn',
    stance: 'sword',
    look: { armour: null, top: [0.3, 0.24, 0.19], chest: [0.22, 0.17, 0.13], cape: [0.46, 0.42, 0.37], headgear: 'dome', beard: true, hair: [0.68, 0.36, 0.14], build: 1.24, bracers: true, shortSleeves: true, plume: [0.42, 0.38, 0.34], legs: [0.24, 0.2, 0.17] },
    scale: [1.07, 1.05, 1.07],
    gear: (f) => battleaxe(f),
  },
  THA: {
    name: 'Sea Guard',
    stance: 'spear',
    look: { armour: 'plate', tabard: [0.86, 0.84, 0.78], headgear: 'nasal', plume: [0.05, 0.42, 0.46], cape: [0.05, 0.32, 0.35], build: 1.06 },
    gear: (f) => {
      trident(f);
      shield(f, { shape: 'round', color: [0.05, 0.38, 0.42], trim: 'M_Gold', size: 0.42 });
    },
  },
  ELD: {
    name: 'Moonbow Rangers',
    stance: 'bow',
    look: { armour: 'mail', tabard: [0.72, 0.76, 0.8], headgear: 'hood', hat: [0.62, 0.68, 0.74], cape: [0.55, 0.62, 0.7], bracers: true },
    gear: (f) => bow(f),
  },
  DRA: {
    name: 'Forge Guard',
    stance: 'sword',
    look: { armour: 'plate', tabard: [0.55, 0.2, 0.04], headgear: 'great', plume: [0.7, 0.24, 0.04], cape: [0.2, 0.17, 0.15], build: 1.36 },
    gear: (f) => warhammer(f),
  },
};

function elite(code) {
  const p = PEOPLES[code];
  const own = ELITE[code];
  const base = { hair: p.hair, beard: p.beard, skin: p.skin, metal: p.metal, trim: 'M_Gold', emblem: true, pouch: false, top: p.second, legs: p.second.map((c) => c * 0.5) };
  return figure(`SM_${code}_Unit_Elite`, own.name, 'character', p.region, {
    clips: soldier,
    scale: own.scale ?? p.scale,
    stance: own.stance,
    look: { ...base, ...own.look },
    mounted: own.mounted,
    gear: own.gear,
  });
}

export const armies = [...Object.keys(PEOPLES).flatMap(army), ...Object.keys(ELITE).map(elite)];
