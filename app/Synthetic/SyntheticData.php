<?php

namespace App\Synthetic;

use App\Infrastructure\DbSettingsRepository;
use App\Models\User;
use App\Modules\Modules;
use DateTimeImmutable;
use Illuminate\Contracts\Container\Container;
use Illuminate\Database\ConnectionInterface;

/**
 * Aduce la zi datele sintetice ale firmei curente, prin sursele modulelor pornite: de
 * unde a rămas fiecare până la $until. Un modul pornit mai târziu își face datele de la
 * începutul datelor sintetice ale firmei (since), ca toate să arate aceeași istorie.
 * Sursele mărfii (StartsBeforeSales) încep cu câteva zile mai devreme.
 *
 * Unde a rămas ține minte în tabela settings („synthetic”: since și, pe sursă, până
 * când). Nu șterge nimic: doar adaugă și face ce ar fi făcut oamenii.
 */
final class SyntheticData
{
    /** Cu câte zile înaintea primelor comenzi începe să vină marfa (StartsBeforeSales). */
    public const DAYS_BEFORE_SALES = 5;

    private const STATE = 'synthetic';

    public function __construct(
        private readonly Modules $modules,
        private readonly Container $app,
        private readonly ConnectionInterface $db,
    ) {
    }

    /**
     * @param string $seed aceeași firmă, aceleași date (identificatorul firmei)
     *
     * @return list<string> ce s-a adăugat și ce s-a făcut, pe module
     */
    public function fill(DateTimeImmutable $until, int $days, string $seed): array
    {
        $state = new DbSettingsRepository($this->db, self::STATE);
        $saved = $state->load();
        $since = is_string($saved['since'] ?? null) ? new DateTimeImmutable($saved['since']) : $until->modify("-{$days} days")->setTime(0, 0);
        $done  = array_filter(is_array($saved['done'] ?? null) ? $saved['done'] : [], 'is_string');

        // „mâna” din aplicație: un dispecer (sau administratorul), ca istoricul să arate ca unul real
        $actor = User::where('role', 'dispecer')->orderBy('id')->first() ?? User::where('role', 'admin')->orderBy('id')->first();

        $work = []; // sursă → [sursa, cronologia ei]
        foreach ($this->modules->syntheticSources() as $class) {
            $source = $this->source($class);
            $start  = $source instanceof StartsBeforeSales ? $since->modify('-' . self::DAYS_BEFORE_SALES . ' days') : $since;
            $from   = isset($done[$class]) ? new DateTimeImmutable($done[$class]) : $start;
            if ($from < $until) {
                $work[$class] = [$source, new Timeline($from, $until, $start, $seed, $this->app, $actor)];
            }
        }
        if ($work === []) {
            return [];
        }

        $report = [];
        foreach ($work as [$source, $timeline]) {
            $report[] = $source->receive($timeline);
        }
        foreach ($work as $class => [$source, $timeline]) {
            $report[] = $source->operate($timeline);
            $done[$class] = $until->format('Y-m-d H:i:s');
        }
        $state->save(['since' => $since->format('Y-m-d H:i:s'), 'done' => $done]);

        return array_values(array_filter($report, static fn (?string $line) => $line !== null));
    }

    /** @param class-string<SyntheticSource> $class */
    private function source(string $class): SyntheticSource
    {
        return $this->app->make($class);
    }
}
