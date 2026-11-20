<?php

namespace App\Modules\Loading\Synthetic;

use App\Synthetic\SyntheticSource;
use App\Synthetic\Timeline;
use Illuminate\Contracts\Container\Container;
use Tms\Loading\InvalidLoad;
use Tms\Loading\LoadingService;
use Tms\Loading\LoadStatus;
use Tms\Planning\PlanRepository;
use Tms\Warehouse\InvalidStockMove;

/**
 * Încărcarea sintetică, prin LoadingService: planul confirmat seara pleacă a doua zi
 * dimineață. Mașinile din flotă se încarcă între 06:30 și 07:30, iar ce pleacă prin
 * transportatori se încarcă între 08:00 și 08:45, înainte să vină curierul.
 */
final class SyntheticLoading implements SyntheticSource
{
    public function __construct(
        private readonly PlanRepository $plans,
        private readonly LoadingService $loading,
    ) {
    }

    public function receive(Timeline $timeline): ?string
    {
        return null;
    }

    public function operate(Timeline $timeline): ?string
    {
        $steps = [];
        for ($day = $timeline->from->modify('-2 days')->setTime(0, 0); $day <= $timeline->until; $day = $day->modify('+1 day')) {
            $date = $day->format('Y-m-d');
            if ($day < $timeline->since->setTime(0, 0) || $this->plans->confirmedAt($date) === null) {
                continue;
            }
            foreach ($this->loading->loads($date) as $load) {
                if ($load->status() === LoadStatus::Loaded) {
                    continue;
                }
                $random = $timeline->random("load|{$date}|{$load->key}");
                $at     = $load->isFleet()
                    ? $day->modify('+1 day')->setTime(6, 30)->modify('+' . $random->getInt(0, 60) . ' minutes')
                    : $day->modify('+1 day')->setTime(8, 0)->modify('+' . $random->getInt(0, 45) . ' minutes');
                if ($timeline->covers($at)) {
                    $steps[] = [$at, $date, $load->key];
                }
            }
        }
        usort($steps, static fn (array $a, array $b) => $a[0] <=> $b[0]); // în ordinea în care s-au întâmplat

        $done = $skipped = 0;
        foreach ($steps as [$at, $date, $key]) {
            try {
                $timeline->at($at, static fn (Container $app) => $app->make(LoadingService::class)->load($date, $key));
                $done++;
            } catch (InvalidLoad|InvalidStockMove) {
                $skipped++; // încărcată de mână între timp sau cu comenzi neculese: rămâne de încărcat
            }
        }

        if ($done === 0 && $skipped === 0) {
            return null;
        }

        return "Încărcare: {$done} " . ($done === 1 ? 'încărcătură' : 'încărcături') . ($skipped ? "; {$skipped} sărite" : '');
    }
}
