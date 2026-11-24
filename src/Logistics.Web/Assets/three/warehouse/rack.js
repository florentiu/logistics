import { createCantileverRack } from "./rack-cantilever.js";
import { createFloorRack } from "./rack-floor.js";
import { createPalletRack } from "./rack-pallet.js";
import { createShelfRack } from "./rack-shelf.js";

// Un raft al depozitului, desenat după felul lui (rack.type, vezi rack-types.js): paletizare,
// polițe, stivuire la sol sau consolă. Fiecare desen e în modulul lui; piesele sunt unite (bake):
// câteva apeluri de desenare pe raft, oricât de lung. Un fel necunoscut (din altă versiune) se
// desenează ca paletizare, ca locațiile lui să se vadă.

const MODELS = {
  pallet: createPalletRack,
  shelf: createShelfRack,
  floor: createFloorRack,
  cantilever: createCantileverRack,
};

/**
 * @param {ReturnType<import("./kit.js").createKit>} kit
 * @param {import("./layout.js").Rack} rack
 * @returns {import("three").Group} raftul, așezat pe hală; userData.labels = plăcuța (se poate ascunde)
 */
export function createRack(kit, rack) {
  return (MODELS[rack.type] ?? createPalletRack)(kit, rack);
}
