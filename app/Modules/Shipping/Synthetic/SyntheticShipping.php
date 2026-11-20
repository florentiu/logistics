<?php

namespace App\Modules\Shipping\Synthetic;

use App\Synthetic\SyntheticSource;
use App\Synthetic\Timeline;
use DateTimeImmutable;
use Illuminate\Contracts\Container\Container;
use Illuminate\Database\ConnectionInterface;
use Random\Randomizer;
use Tms\Shipping\InvalidTransition;
use Tms\Shipping\ShipmentEvent;
use Tms\Shipping\ShipmentStatus;
use Tms\Shipping\ShippingService;

/**
 * Drumul sintetic al expedierilor născute din planurile confirmate: dispecerul scrie
 * AWB-ul în seara zilei, apoi transportatorul trimite stările (predată, în tranzit, în
 * livrare, livrată). Câteva au probleme (destinatar absent, adresă incompletă) și se
 * livrează a doua zi sau se întorc; câteva rămân uitate fără AWB. Totul prin
 * ShippingService, cu ora fiecărui pas, deci pașii și istoricul arată ca unii reali.
 */
final class SyntheticShipping implements SyntheticSource
{
    private const ISSUES = ['Destinatar absent', 'Adresă incompletă', 'Refuzat la livrare', 'Colet deteriorat la transport'];

    public function __construct(private readonly ConnectionInterface $db)
    {
    }

    public function receive(Timeline $timeline): ?string
    {
        return null;
    }

    public function operate(Timeline $timeline): ?string
    {
        $open = $this->db->table('shipments')
            ->where('plan_date', '>=', $timeline->since->format('Y-m-d'))
            ->whereNotIn('status', array_map(static fn (ShipmentStatus $s) => $s->value, array_filter(ShipmentStatus::cases(), static fn (ShipmentStatus $s) => $s->isFinal())))
            ->orderBy('id')
            ->get(['id', 'order_number', 'plan_date', 'updated_at']);

        $steps = [];
        foreach ($open as $row) {
            $last = new DateTimeImmutable((string) $row->updated_at); // pașii de până la ultima schimbare s-au făcut deja
            foreach (self::steps($timeline->random("shipment|{$row->order_number}"), new DateTimeImmutable((string) $row->plan_date)) as [$at, $to, $note]) {
                if ($timeline->covers($at) && $at > $last) {
                    $steps[] = [$at, (int) $row->id, $to, $note];
                }
            }
        }
        usort($steps, static fn (array $a, array $b) => $a[0] <=> $b[0]); // în ordinea în care s-au întâmplat

        $done = $skipped = 0;
        foreach ($steps as [$at, $id, $to, $note]) {
            try {
                // AWB-ul îl scrie dispecerul; stările vin de la transportator (în istoric: Sistem)
                $timeline->at($at, static fn (Container $app) => $to === null
                    ? $app->make(ShippingService::class)->book($id, $note)
                    : $app->make(ShippingService::class)->changeStatus($id, $to, $note, ShipmentEvent::CARRIER), byDispatcher: $to === null);
                $done++;
            } catch (InvalidTransition) {
                $skipped++; // schimbată de mână între timp, sau transportator cu integrare (AWB-ul vine din API)
            }
        }

        if ($done === 0 && $skipped === 0) {
            return null;
        }

        return "Expedieri: {$done} pași (AWB, predări, livrări, probleme)" . ($skipped ? "; {$skipped} săriți" : '');
    }

    /**
     * Pașii unei expedieri a planului zilei $day: [ora, starea nouă (null = AWB), nota sau AWB-ul].
     *
     * @return list<array{0: DateTimeImmutable, 1: ?ShipmentStatus, 2: string}>
     */
    private static function steps(Randomizer $random, DateTimeImmutable $day): array
    {
        $fate = $random->getInt(1, 100);
        if ($fate <= 3) {
            return []; // uitată: rămâne fără AWB
        }
        $at = static fn (int $days, int $hour, int $minute, int $spread) => $day->modify("+{$days} days")->setTime($hour, $minute)->modify('+' . $random->getInt(0, $spread) . ' minutes');

        $steps = [
            [$at(0, 18, 45, 75), null, '9' . str_pad((string) $random->getInt(0, 99_999_999_999), 11, '0', STR_PAD_LEFT)],
            [$at(1, 9, 0, 120), ShipmentStatus::HandedOver, 'Preluată de curier'],
            [$at(1, 13, 0, 240), ShipmentStatus::InTransit, 'În tranzit spre localitatea de destinație'],
            [$at(2, 7, 30, 120), ShipmentStatus::OutForDelivery, 'La curierul de livrare'],
        ];
        if ($fate > 8) {
            return [...$steps, [$at(2, 10, 0, 420), ShipmentStatus::Delivered, 'Livrată']];
        }

        $steps[] = [$at(2, 11, 0, 300), ShipmentStatus::Issue, self::ISSUES[$random->getInt(0, count(self::ISSUES) - 1)]];

        return $fate <= 6
            ? [...$steps, [$at(3, 11, 0, 240), ShipmentStatus::Delivered, 'Livrată la a doua încercare']]
            : [...$steps, [$at(5, 10, 0, 120), ShipmentStatus::Returned, 'Întoarsă la expeditor']];
    }
}
