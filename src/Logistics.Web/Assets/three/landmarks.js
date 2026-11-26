import * as THREE from "three";

// Cele două etichete HTML puse peste scenă la capetele spațiului de încărcare (<span data-landmark>,
// de pildă „Cabină” și „Uși spate”): fiecare urmează punctul ei pe ecran și rămâne în cadru, iar
// dacă s-ar acoperi (privite din capăt), se despart pe verticală.
export function createLandmarks(container, [first, second]) {
  const marks = [first, second].map((id) => ({
    id,
    label: container.querySelector(`[data-landmark="${id}"]`),
    anchor: new THREE.Vector3(),
    screen: new THREE.Vector3(),
  }));

  /** Eticheta cu id-ul dat stă la punctul (x, y, z) din scenă. */
  function place(id, x, y, z) {
    const mark = marks.find((m) => m.id === id);
    mark.anchor.set(x, y, z);
    mark.label.hidden = false;
  }

  /** Mută etichetele după cameră (după fiecare cadru); width, height: mărimea scenei pe ecran. */
  function update(camera, width, height) {
    if (!width || !height || marks.some(({ label }) => label.hidden)) return;
    const clamp = THREE.MathUtils.clamp;
    for (const mark of marks) {
      mark.screen.copy(mark.anchor).project(camera);
      mark.screen.x = clamp((mark.screen.x + 1) * width / 2, 44, width - 44);
      mark.screen.y = clamp((1 - mark.screen.y) * height / 2, 14, height - 14);
    }
    const [a, b] = marks;
    if (Math.abs(a.screen.x - b.screen.x) < 78 && Math.abs(a.screen.y - b.screen.y) < 25) {
      const middle = clamp((a.screen.y + b.screen.y) / 2, 26, height - 26);
      a.screen.y = middle - 12;
      b.screen.y = middle + 12;
    }
    for (const { label, screen } of marks) {
      const position = `translate(${Math.round(screen.x)}px, ${Math.round(screen.y)}px) translate(-50%, -50%)`;
      if (label.style.transform !== position) label.style.transform = position;
    }
  }

  function hide() {
    for (const { label } of marks) label.hidden = true;
  }

  return { place, update, hide };
}
