<?php

namespace App\Modules\Shipping\Http;

use App\Http\Controllers\Controller;
use App\Modules\Shipping\Infrastructure\ShipmentSearch;
use Illuminate\Http\Request;
use Illuminate\View\View;
use Tms\Planning\PlanService;
use Tms\Shipping\Gateway\Gateways;
use Tms\Shipping\ShipmentStatus;
use Tms\Shipping\ShippingService;

/**
 * Expedieri: meniul de stări (cu câte expedieri are fiecare) și lista, cu filtre
 * (?status=in_transit, ?q=comandă/client/AWB, ?carrier=). Randată pe server.
 */
class ShipmentsController extends Controller
{
    private const PER_PAGE = 50;

    public function index(Request $request, ShippingService $shipping, ShipmentSearch $search, PlanService $planning, Gateways $gateways): View
    {
        $status   = ShipmentStatus::tryFrom((string) $request->query('status'));
        $carriers = $planning->settings()->rules->carriers;
        $carrier  = in_array((string) $request->query('carrier'), $carriers->ids(), true) ? (string) $request->query('carrier') : '';
        $text     = trim((string) $request->query('q'));
        $counts   = $shipping->counts();

        return view('shipping::index', [
            'title'    => 'Expedieri',
            'rows'     => $search->query($status?->value, $text, $carrier)->paginate(self::PER_PAGE)->withQueryString()->through(static fn ($row) => (array) $row),
            'counts'   => $counts,
            'total'    => array_sum($counts),
            'status'   => $status,
            'carriers' => $carriers,
            // transportatorii cu integrare: AWB generat, etichetă și stări prin API
            'automatic' => array_combine($carriers->ids(), array_map($gateways->isAutomatic(...), $carriers->list)),
            'filters'  => ['status' => $status->value ?? '', 'q' => $text, 'carrier' => $carrier],
        ]);
    }
}
