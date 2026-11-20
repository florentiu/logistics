// Așezarea coletelor în spațiul de încărcare.
//
// Unități: cm. Axele:
//   x = de la peretele din față (cabina) spre uși
//   y = în sus
//   z = pe lățime
//
// Reguli: coletele stau mereu cu fața în sus și se pot roti doar pe podea (90°).
// Se încarcă de la cabină spre uși: întâi rândul din față, pe podea, apoi în
// sus, apoi mai spre spate. Un colet pus pe altele trebuie să stea pe ele cu
// cel puțin MIN_SUPPORT din bază.

const MIN_SUPPORT = 0.7;

/**
 * Așază coletele în ordinea primită.
 * @returns {{ placed: Array<{x,y,z,l,w,h,parcel}>, rejected: Array }}
 */
export function packAll(cargo, parcels) {
  const placed = [];
  const rejected = [];
  const points = [{ x: 0, y: 0, z: 0 }];

  for (const parcel of parcels) {
    const box = findSpot(cargo, placed, points, parcel);
    if (!box) {
      rejected.push(parcel);
      continue;
    }

    placed.push(box);
    points.push(
      { x: box.x + box.l, y: box.y, z: box.z }, // în spatele lui
      { x: box.x, y: box.y + box.h, z: box.z }, // deasupra lui
      { x: box.x, y: box.y, z: box.z + box.w }, // lângă el
    );
    points.sort((a, b) => a.x - b.x || a.y - b.y || a.z - b.z);
  }

  return { placed, rejected };
}

function findSpot(cargo, placed, points, parcel) {
  const orientations =
    parcel.l === parcel.w
      ? [[parcel.l, parcel.w]]
      : [
          [parcel.l, parcel.w],
          [parcel.w, parcel.l],
        ];

  for (const point of points) {
    for (const [l, w] of orientations) {
      const box = { ...point, l, w, h: parcel.h, parcel };
      if (fits(cargo, box) && !placed.some((other) => overlaps(other, box)) && isSupported(placed, box)) {
        return box;
      }
    }
  }
  return null;
}

const fits = (cargo, b) => b.x + b.l <= cargo.l && b.y + b.h <= cargo.h && b.z + b.w <= cargo.w;

const overlaps = (a, b) =>
  a.x < b.x + b.l && b.x < a.x + a.l &&
  a.y < b.y + b.h && b.y < a.y + a.h &&
  a.z < b.z + b.w && b.z < a.z + a.w;

function isSupported(placed, b) {
  if (b.y === 0) return true;

  let area = 0;
  for (const o of placed) {
    if (o.y + o.h !== b.y) continue;
    const dx = Math.min(b.x + b.l, o.x + o.l) - Math.max(b.x, o.x);
    const dz = Math.min(b.z + b.w, o.z + o.w) - Math.max(b.z, o.z);
    if (dx > 0 && dz > 0) area += dx * dz;
  }
  return area >= MIN_SUPPORT * b.l * b.w;
}
