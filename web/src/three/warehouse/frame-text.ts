import type { FrameSummary } from '../frame-stats.ts'
import { formatDecimal, formatNumber } from '../../ui/format.ts'
import type { WarehouseView } from './view.ts'

// Ce scrie contorul de cadre peste o scenă de depozit (?perf=1: Locații 3D, pagina de probă), din ultima secundă a
// vederii (măsurată cu measure). Scena se desenează doar când se schimbă ceva: în repaus contorul spune asta, iar
// cadrele pe secundă se măsoară cât se desenează încontinuu. Cu procesorul puțin ocupat și totuși cadre puține, placa
// video nu ține pasul.

/** Contorul: cadrele pe secundă, cât durează unul și cât lucrează procesorul, ce se desenează și câți pixeli. */
export function frameText(stats: FrameSummary | null | 'idle', view: Pick<WarehouseView, 'pixels' | 'quality'>) {
  if (stats === 'idle') return 'În repaus: nu se desenează nimic.'
  if (!stats) return 'Se măsoară: rotește camera câteva secunde…'
  const { width, height } = view.pixels
  return [
    // sub 10 cadre pe secundă, cu o zecimală: „0,3”, nu „0”
    `${formatDecimal(stats.fps, stats.fps < 10 ? 1 : 0)} cadre/s · ${formatDecimal(stats.frameMs, 1)} ms pe cadru`,
    `procesorul: ${formatDecimal(stats.cpuMs, 1)} ms pe cadru`,
    `${formatNumber(stats.triangles)} triunghiuri · ${formatNumber(stats.calls)} apeluri`,
    `${formatNumber(width)} × ${formatNumber(height)} px · calitate ${view.quality === 'low' ? 'redusă' : 'înaltă'}`,
  ].join('\n')
}

/** Ce măsoară vederea acum: ultima secundă, „idle” în repaus sau null cât încă nu s-a măsurat. */
export const frameStatsOf = (view: Pick<WarehouseView, 'drawing' | 'stats'>) => (view.drawing ? view.stats : 'idle')
