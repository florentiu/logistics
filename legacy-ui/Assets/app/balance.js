// Echilibrul mărfii așezate (packing.js): centrul ei de greutate și ce spune despre el Codul CTU
// (IMO/ILO/UNECE Code of Practice for Packing of Cargo Transport Units, 2014, anexa 7).
//
// - Pe lungime, la container (§3.1.4): centrul de greutate al mărfii stă lângă mijlocul lungimii,
//   cu o excentricitate de ±5% în general; până la ±10% se acceptă, pentru că spreaderele
//   moderne o pot compensa. Codul nu spune din ce se ia procentul. Aici e citirea mai strictă, a
//   ghidurilor de amarare: banda de 5% (10%) din lungime, cu mijlocul ei la jumătatea
//   containerului, adică ±30 cm (±60 cm) la un 40'.
// - Pe lungime, la camion (§3.1.7): toată sarcina utilă se poate folosi doar cu centrul în limite
//   strânse în jurul mijlocului, iar limitele sunt în diagrama de încărcare a vehiculului.
// - Pe înălțime (§1.11): sub jumătatea înălțimii spațiului.
// - Pe lățime (§1.11): aproape de mijloc; Codul nu dă o limită, deci se arată doar abaterea.

const BAND = 0.05; // §3.1.4, în general
const SPREADER_BAND = 0.1; // §3.1.4, cu spreadere care compensează

/** Centrul de greutate al mărfii (în unitatea spațiului) și greutatea ei, sau null fără greutăți. */
export function centreOfGravity(placed) {
  let kg = 0;
  let x = 0;
  let y = 0;
  let z = 0;
  for (const box of placed) {
    const mass = box.item.kg ?? 0;
    kg += mass;
    x += mass * (box.x + box.l / 2);
    y += mass * (box.y + box.h / 2);
    z += mass * (box.z + box.w / 2);
  }
  return kg > 0 ? { x: x / kg, y: y / kg, z: z / kg, kg } : null;
}

/**
 * Așezarea mutată toată spre uși, cât să-și aducă centrul de greutate la mijlocul lungimii (cât
 * lasă locul liber de la uși): o încărcătură parțială nu rămâne toată la capăt. Pozițiile dintre
 * bucăți nu se schimbă, deci nici regulile lor.
 */
export function centred(space, placed) {
  const centre = centreOfGravity(placed);
  if (!centre) return placed;
  const free = space.l - Math.max(...placed.map((box) => box.x + box.l));
  const shift = Math.round(Math.min(free, Math.max(0, space.l / 2 - centre.x)));
  return shift > 0 ? placed.map((box) => ({ ...box, x: box.x + shift })) : placed;
}

/**
 * Echilibrul în spațiul { l, w, h, kind: "container" | "truck" }, sau null fără greutăți.
 * along: abaterea de la mijlocul lungimii (spre uși e pozitivă), ca parte din lungime, și nivelul:
 * "ok", "spreader" (doar cu spreadere care compensează), "off" (prea departe), "diagram" (camionul:
 * se judecă după diagrama lui). across: abaterea de la mijlocul lățimii. low: centrul e sub jumătatea
 * înălțimii.
 */
export function balance(space, placed) {
  const centre = centreOfGravity(placed);
  if (!centre) return null;

  const offset = centre.x - space.l / 2;
  const ratio = Math.abs(offset) / space.l;
  return {
    centre,
    along: { offset, ratio, level: space.kind === "truck" ? "diagram" : alongLevel(ratio) },
    across: { offset: centre.z - space.w / 2 },
    low: centre.y <= space.h / 2,
  };
}

function alongLevel(ratio) {
  if (ratio <= BAND / 2) return "ok";
  return ratio <= SPREADER_BAND / 2 ? "spreader" : "off";
}
