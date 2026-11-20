<?php

namespace App\Modules\Warehouse\Attention;

use App\Attention\Attention;
use App\Attention\AttentionSource;
use App\Attention\Severity;
use Tms\Shared\Clock;
use Tms\Warehouse\Location;
use Tms\Warehouse\Pick;
use Tms\Warehouse\PickingService;
use Tms\Warehouse\PickLine;
use Tms\Warehouse\PickRepository;
use Tms\Warehouse\PickStatus;
use Tms\Warehouse\StockItem;
use Tms\Warehouse\WarehouseRepository;
use Tms\Warehouse\WarehouseService;

/**
 * Ce e de rezolvat în depozit: listele cu lipsuri care se pot completa acum din stoc,
 * comenzile care nu au stoc destul, listele de culegere rămase nefăcute, marfa care stă în zona de recepție de prea mult timp (ocupă spațiul
 * de la rampe și nu se poate culege), comenzile fără listă și locațiile blocate.
 */
final class StockAttention implements AttentionSource
{
    /** După câte ore marfa din recepție e „de depozitat”. */
    private const WAITING_HOURS = 2;

    /** După câte ore o listă de culegere nefăcută e întârziată. */
    private const PICK_HOURS = 3;

    public function __construct(
        private readonly WarehouseService $service,
        private readonly WarehouseRepository $warehouse,
        private readonly PickingService $picking,
        private readonly PickRepository $picks,
        private readonly Clock $clock,
    ) {
    }

    public function items(): array
    {
        $items = [];
        $open  = $this->picks->withStatus(PickStatus::Open);

        // lipsurile: cele care se pot completa din stocul intrat între timp sunt de făcut acum
        $refillable = $this->picking->refillable();
        if ($refillable !== []) {
            $items[] = new Attention(
                'warehouse.refill',
                Severity::Warning,
                count($refillable) === 1 ? "Lista comenzii {$refillable[0]->orderNumber} se poate completa din stoc" : count($refillable) . ' liste se pot completa din stoc',
                'Marfa care lipsea a intrat între timp. Completează lipsurile din pagina Culegere.',
                'warehouse/picking',
            );
        }
        $completable = array_flip(array_map(static fn (Pick $p) => (int) $p->id, $refillable));
        $short       = array_values(array_filter($open, static fn (Pick $p) => $p->isShort() && ! isset($completable[(int) $p->id])));
        if ($short !== []) {
            $missing = array_values(array_unique(array_merge(...array_map(static fn (Pick $p) => array_map(static fn (PickLine $l) => $l->name, array_filter($p->lines, static fn (PickLine $l) => $l->isMissing())), $short))));
            $items[] = new Attention(
                'warehouse.short',
                Severity::Warning,
                count($short) === 1 ? "Comanda {$short[0]->orderNumber} nu are stoc destul" : count($short) . ' comenzi nu au stoc destul',
                'Lipsesc: ' . implode(', ', array_slice($missing, 0, 4)) . (count($missing) > 4 ? ' …' : '') . '.',
                'warehouse/picking',
            );
        }

        $late = array_values(array_filter($open, fn (Pick $p) => $p->createdAt <= $this->clock->now()->modify('-' . self::PICK_HOURS . ' hours')));
        if ($late !== []) {
            $items[] = new Attention(
                'warehouse.picking',
                Severity::Warning,
                count($late) === 1 ? "Comanda {$late[0]->orderNumber} nu e culeasă" : count($late) . ' comenzi neculese',
                'Listele de culegere așteaptă de peste ' . self::PICK_HOURS . ' ore; cea mai veche de la ' . $late[0]->createdAt->format('d.m, H:i') . '.',
                'warehouse/picking',
            );
        }

        $limit   = $this->clock->now()->modify('-' . self::WAITING_HOURS . ' hours');
        $waiting = array_values(array_filter($this->service->waiting(), static fn (StockItem $i) => $i->since <= $limit));
        if ($waiting !== []) {
            $items[] = new Attention(
                'warehouse.putaway',
                Severity::Warning,
                count($waiting) === 1 ? "{$waiting[0]->productName} așteaptă depozitarea" : count($waiting) . ' produse așteaptă depozitarea',
                'În zona de recepție de peste ' . self::WAITING_HOURS . ' ore; cel mai vechi de la ' . $waiting[0]->since->format('d.m, H:i') . '.',
                'warehouse/putaway',
            );
        }

        $pending = count($this->picking->pending());
        if ($pending > 0) {
            $items[] = new Attention(
                'warehouse.pending',
                Severity::Info,
                $pending === 1 ? 'O comandă fără listă de culegere' : "{$pending} comenzi fără listă de culegere",
                'Fă listele din pagina Culegere.',
                'warehouse/picking',
            );
        }

        $blocked = array_values(array_filter($this->warehouse->locations(), static fn (Location $l) => $l->isBlocked()));
        if ($blocked !== []) {
            $items[] = new Attention(
                'warehouse.blocked',
                Severity::Info,
                count($blocked) === 1 ? "Locația {$blocked[0]->code} e blocată" : count($blocked) . ' locații blocate',
                count($blocked) === 1 ? "{$blocked[0]->blockedReason}." : implode(', ', array_map(static fn (Location $l) => $l->code, array_slice($blocked, 0, 5))) . (count($blocked) > 5 ? ' …' : '') . '.',
                'warehouse/locations',
            );
        }

        return $items;
    }
}
