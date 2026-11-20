<?php

namespace App\Modules\ETransport\Attention;

use App\Attention\Attention;
use App\Attention\AttentionSource;
use App\Attention\Severity;
use Tms\ETransport\ETransport;
use Tms\Planning\PlannedOrder;
use Tms\Planning\PlanService;

/**
 * Declarațiile e-Transport de azi nu se pot face dacă lipsesc datele firmei (denumire,
 * CUI, strada depozitului): apare doar când azi sunt livrări cu flota care cer declarație.
 */
final class DeclarationAttention implements AttentionSource
{
    public function __construct(private readonly PlanService $planning)
    {
    }

    public function items(): array
    {
        $settings = $this->planning->settings();
        $missing  = new ETransport($settings->company, $settings->depot)->missingCompanyData();
        if ($missing === []) {
            return []; // fără să calculăm planul: de cele mai multe ori datele firmei sunt complete
        }

        $required = 0;
        foreach ($this->planning->plan()->plan->trips as $trip) {
            $required += count(array_filter($trip->stops, static fn (PlannedOrder $stop) => ETransport::isRequired($stop->order)));
        }
        if ($required === 0) {
            return [];
        }

        return [new Attention(
            'etransport.company',
            Severity::Warning,
            'Lipsesc datele firmei pentru e-Transport',
            ($required === 1 ? 'O livrare de azi cere' : "{$required} livrări de azi cer") . ' declarație. Completează în Setări: ' . implode(', ', $missing) . '.',
            'settings',
        )];
    }
}
