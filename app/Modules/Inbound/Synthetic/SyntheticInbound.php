<?php

namespace App\Modules\Inbound\Synthetic;

use App\Synthetic\Catalog;
use App\Synthetic\Cui;
use App\Synthetic\StartsBeforeSales;
use App\Synthetic\Timeline;
use Closure;
use DateTimeImmutable;
use Illuminate\Contracts\Container\Container;
use Illuminate\Database\ConnectionInterface;
use Random\Engine\Mt19937;
use Random\Randomizer;
use Tms\Geo\Locations;
use Tms\Inbound\Arrival;
use Tms\Inbound\ArrivalLine;
use Tms\Inbound\ArrivalRepository;
use Tms\Inbound\ArrivalStatus;
use Tms\Inbound\InboundRules;
use Tms\Inbound\InboundService;
use Tms\Inbound\InvalidArrivalStep;

/**
 * Sosiri sintetice. Avizele vin „din ERP” cu o zi înainte, pe la 15:00: în zilele
 * lucrătoare 8–13 camioane, programate în valuri de câte o oră și jumătate pe toate
 * rampele în afară de una (pentru întârzieri). Apoi, ziua sosirii, prin InboundService: camioanele vin (cele
 * mai multe la timp, unele cu întârziere, câteva deloc), așteaptă la poartă (uneori
 * prea mult), trag la rampă, sunt recepționate (unele cu lipsuri sau marfă
 * deteriorată) și pleacă; o parte din diferențe se lămuresc a doua zi.
 *
 * Avizele aduc din fiecare produs cam cât se vinde, plus o rezervă, și încep cu câteva
 * zile înaintea comenzilor (StartsBeforeSales): depozitul are marfă din prima zi.
 *
 * Numerele avizelor sunt ale zilei (AVZ-aallzzNN), deci o zi nu se anunță de două ori.
 */
final class SyntheticInbound implements StartsBeforeSales
{
    /** Câte camioane pe zi, după ziua săptămânii (1 = luni). */
    private const PER_DAY = [1 => [9, 13], 2 => [8, 12], 3 => [8, 12], 4 => [8, 12], 5 => [9, 13], 6 => [2, 4], 7 => [0, 0]];

    /** Câte produse are un aviz: cel puțin, cel mult. */
    private const LINES = [1, 5];

    /** Cât aduc avizele peste ce se vinde: rezerva pentru lipsuri, marfă deteriorată și zilele aglomerate. */
    private const SURPLUS = 1.15;

    private const SUPPLIER_NAME = ['Textil', 'Hârtia', 'Plast', 'Cosmetic', 'Mobila', 'Electro', 'Ambalaj', 'Casa'];

    private const SUPPLIER_KIND = ['Prod', 'Import', 'Industries', 'Fabrica', 'Distribuție'];


    private const RESOLUTIONS = ['Furnizorul trimite diferența cu următorul transport', 'Notă de credit primită, introdusă în ERP', 'Marfa deteriorată returnată furnizorului'];

    public function __construct(
        private readonly ArrivalRepository $arrivals,
        private readonly InboundRules $rules,
        private readonly ConnectionInterface $db,
    ) {
    }

    public function receive(Timeline $timeline): ?string
    {
        $suppliers = $this->suppliers($timeline);
        $added     = 0;

        // ziua de mâine se anunță azi: până la ziua de după $until
        for ($day = $timeline->since->setTime(0, 0); $day <= $timeline->until->modify('+1 day'); $day = $day->modify('+1 day')) {
            $random    = $timeline->random('arrivals|' . $day->format('Y-m-d'));
            $announced = $day->modify('-1 day')->setTime(15, 0)->modify('+' . $random->getInt(0, 180) . ' minutes');
            if ($announced > $timeline->until) {
                continue;
            }
            [$min, $max] = self::PER_DAY[(int) $day->format('N')];
            for ($i = 0, $count = $random->getInt($min, $max); $i < $count; $i++) {
                $number = 'AVZ-' . $day->format('ymd') . sprintf('%02d', $i + 1);
                if ($this->arrivals->findByNumber($number) !== null) {
                    continue;
                }
                // valuri de câte o oră și jumătate, pe toate rampele în afară de una, ținută liberă pentru întârzieri
                $planned  = max(1, $this->rules->docks - 1);
                $supplier = $suppliers[$random->getInt(0, count($suppliers) - 1)];
                $expected = $day->setTime(7, 0)->modify('+' . (intdiv($i, $planned) * 90 + $random->getInt(0, 1) * 30) . ' minutes');
                $this->arrivals->save(Arrival::announce(
                    $number, $supplier['name'], $supplier['cui'], $expected, $this->rules->slotMinutes,
                    $i % $planned + 1, $supplier['plate'], $this->lines($random), $announced,
                ));
                $added++;
            }
        }

        return $added > 0 ? "Sosiri: {$added} avize noi" : null;
    }

    public function operate(Timeline $timeline): ?string
    {
        $open = $this->db->table('arrivals')
            ->where('expected_at', '>=', $timeline->since->modify('-1 day')->format('Y-m-d 00:00:00'))
            ->where(fn ($q) => $q->whereNotIn('status', [ArrivalStatus::Departed->value, ArrivalStatus::Cancelled->value])->orWhere(fn ($r) => $r->whereNull('resolved_at')->whereNotNull('received_at')))
            ->orderBy('expected_at')
            ->get(['id', 'number', 'expected_at', 'dock', 'plate', 'status', 'arrived_at', 'docked_at', 'received_at', 'departed_at', 'resolved_at']);

        $steps = [];
        foreach ($open as $row) {
            // pașii făcuți deja (într-o rulare de dinainte sau de mână) nu se mai fac
            $did = array_keys(array_filter([
                'cancel'   => $row->status !== ArrivalStatus::Scheduled->value,
                'check-in' => $row->arrived_at !== null,
                'dock'     => $row->docked_at !== null,
                'receive'  => $row->received_at !== null,
                'depart'   => $row->departed_at !== null,
                'resolve'  => $row->resolved_at !== null,
            ]));
            foreach ($this->steps($timeline->random("arrival|{$row->number}"), (int) $row->id, new DateTimeImmutable((string) $row->expected_at), (int) $row->dock, (string) $row->plate) as [$at, $kind, $work]) {
                if ($timeline->covers($at) && ! in_array($kind, $did, true)) {
                    $steps[] = [$at, $work];
                }
            }
        }
        usort($steps, static fn (array $a, array $b) => $a[0] <=> $b[0]); // în ordinea în care s-au întâmplat

        $done = $skipped = 0;
        foreach ($steps as [$at, $work]) {
            try {
                $timeline->at($at, static fn (Container $app) => $work($app->make(InboundService::class)));
                $done++;
            } catch (InvalidArrivalStep) {
                $skipped++; // schimbată de mână între timp, sau nicio rampă liberă: camionul mai așteaptă
            }
        }

        if ($done === 0 && $skipped === 0) {
            return null;
        }

        return "Sosiri: {$done} pași (poartă, rampă, recepție, plecare)" . ($skipped ? "; {$skipped} săriți" : '');
    }

    /**
     * Ce se întâmplă cu o sosire: ora, felul și pasul.
     *
     * @return list<array{0: DateTimeImmutable, 1: string, 2: Closure(InboundService): mixed}>
     */
    private function steps(Randomizer $random, int $id, DateTimeImmutable $expected, int $dock, string $plate): array
    {
        $fate = $random->getInt(1, 100);
        if ($fate <= 2) {
            return [[$expected->modify('-3 hours'), 'cancel', static fn (InboundService $s) => $s->cancel($id)]]; // anulat de furnizor
        }
        if ($fate <= 5) {
            return [[$expected->modify('+1 day')->setTime(9, 0), 'cancel', static fn (InboundService $s) => $s->cancel($id)]]; // n-a venit: anulat a doua zi
        }

        // întârziat (25–80 min) sau cam la ora programată (cu 20 min înainte – 12 min după)
        $arrived  = $expected->modify(sprintf('%+d minutes', $fate <= 15 ? $random->getInt(25, 80) : $random->getInt(-20, 12)));
        // de obicei 5–20 min la poartă; uneori 35–60 (prea mult)
        $docked   = $arrived->modify('+' . ($fate > 15 && $fate <= 23 ? $random->getInt(35, 60) : $random->getInt(5, 20)) . ' minutes');
        $received = $docked->modify('+' . $random->getInt(35, 80) . ' minutes');
        $departed = $received->modify('+' . $random->getInt(10, 25) . ' minutes');
        $issues   = $random->getInt(1, 100) <= 14; // 14% din recepții au diferențe
        $settled  = $random->getInt(1, 100) <= 55; // din ele, 55% se lămuresc a doua zi
        $resolved = $issues && $settled ? $received->modify('+1 day')->setTime(10, 0)->modify('+' . $random->getInt(0, 360) . ' minutes') : null;
        $seed     = $random->getInt(0, PHP_INT_MAX);
        $docks    = $this->rules->dockNumbers();
        $note     = self::RESOLUTIONS[$random->getInt(0, count(self::RESOLUTIONS) - 1)];

        $steps = [
            [$arrived, 'check-in', static fn (InboundService $s) => $s->checkIn($id, $plate)],
            // la rampa programată sau, dacă e ocupată, la prima liberă
            [$docked, 'dock', static function (InboundService $s) use ($id, $dock, $docks) {
                $busy = new InvalidArrivalStep('Nicio rampă liberă.');
                foreach ([$dock, ...array_diff($docks, [$dock])] as $candidate) {
                    try {
                        return $s->dock($id, $candidate);
                    } catch (InvalidArrivalStep $e) {
                        $busy = $e;
                    }
                }
                throw $busy;
            }],
            [$received, 'receive', fn (InboundService $s) => $s->receive($id, $this->counts($this->arrivals->find($id)->lines ?? [], $issues, $seed))],
            [$departed, 'depart', static fn (InboundService $s) => $s->depart($id)],
        ];
        if ($resolved !== null) {
            $steps[] = [$resolved, 'resolve', static fn (InboundService $s) => $s->resolve($id, $note)];
        }

        return $steps;
    }

    /**
     * Cantitățile recepției: cum s-au anunțat sau, la o sosire cu diferențe, câteva
     * produse cu lipsuri sau unități deteriorate.
     *
     * @param list<ArrivalLine> $lines
     *
     * @return array<string, array{received: float, damaged: float}>
     */
    private function counts(array $lines, bool $issues, int $seed): array
    {
        $random = new Randomizer(new Mt19937($seed));
        $counts = [];
        foreach ($lines as $i => $line) {
            $received = $line->expected;
            $damaged  = 0.0;
            if ($issues && ($i === 0 || $random->getInt(1, 3) === 1)) {
                if ($random->getInt(1, 2) === 1) {
                    $received = max(0.0, $line->expected - $random->getInt(1, max(1, (int) ($line->expected * 0.1)))); // lipsă
                } else {
                    $damaged = (float) $random->getInt(1, 3); // deteriorate
                }
            }
            $counts[$line->code] = ['received' => $received, 'damaged' => min($damaged, $received)];
        }

        return $counts;
    }

    /**
     * Produsele unui aviz, în ambalaje întregi. O linie aduce, în medie, partea ei din ce
     * se vinde pe săptămână din produs (Catalog::WEEKLY_NET_KG), plus rezerva: fiecare
     * produs vine de atâtea ori pe săptămână câte linii îi revin din camioanele săptămânii.
     *
     * @return list<ArrivalLine>
     */
    private function lines(Randomizer $random): array
    {
        $trucks = array_sum(array_map(static fn (array $range) => ($range[0] + $range[1]) / 2, self::PER_DAY));
        $lines  = $trucks * (self::LINES[0] + self::LINES[1]) / 2 / count(Catalog::PRODUCTS); // pe produs, pe săptămână
        $kg     = Catalog::WEEKLY_NET_KG * self::SURPLUS / $lines;

        return array_map(
            static function (array $p) use ($random, $kg): ArrivalLine {
                $packs = max(1, (int) round($kg * $random->getInt(50, 150) / 100 / ($p['kg'] * $p['pack'])));

                return new ArrivalLine($p['sku'], $p['name'], $p['unit'], (float) ($packs * $p['pack']));
            },
            array_slice($random->shuffleArray(Catalog::PRODUCTS), 0, $random->getInt(self::LINES[0], self::LINES[1])),
        );
    }

    /**
     * Furnizorii firmei (aceiași la fiecare rulare), fiecare cu camionul lui.
     *
     * @return list<array{name: string, cui: string, plate: string}>
     */
    private function suppliers(Timeline $timeline): array
    {
        $random    = $timeline->random('suppliers');
        $counties  = array_values(array_unique(array_column(Locations::CITIES, 1)));
        $suppliers = [];
        $names     = [];
        while (count($suppliers) < 24) {
            $name = self::SUPPLIER_NAME[$random->getInt(0, count(self::SUPPLIER_NAME) - 1)] . ' ' . self::SUPPLIER_KIND[$random->getInt(0, count(self::SUPPLIER_KIND) - 1)] . ' SRL';
            if (isset($names[$name])) {
                continue;
            }
            $names[$name] = true;
            $letters      = implode('', array_map(static fn () => 'ABCDEFGHJKLMNPRSTUVXYZ'[$random->getInt(0, 21)], range(1, 3)));
            $suppliers[]  = [
                'name'  => $name,
                'cui'   => Cui::random($random),
                'plate' => $counties[$random->getInt(0, count($counties) - 1)] . ' ' . $random->getInt(10, 99) . " {$letters}",
            ];
        }

        return $suppliers;
    }
}
