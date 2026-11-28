// Configurația depozitului: măsurile comune ale mărfii de pe rafturi (m). Restul configurației (rafturile, zonele,
// rampele) vine aici odată cu scena depozitului.

/**
 * Paletul EUR (m): 0,8 lățime (spre culoar), 1,2 adâncime, 0,144 înălțime. Pe un raft de paletizare stă câte unul la
 * fiecare 0,9 m din lățimea coloanei, ca la capacitatea locației (LocationSpace.PalletPitch): o coloană de 1,8 m ia
 * doi.
 */
export const PALLET = { w: 0.8, d: 1.2, h: 0.144, pitch: 0.9 }
