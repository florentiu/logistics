<?php

use App\Attention\AttentionSource;
use App\Modules\Area;
use App\Modules\MenuItem;
use App\Modules\Module;
use App\Modules\Modules;
use App\Search\SearchSource;
use App\Synthetic\SyntheticSource;
use App\Synthetic\Timeline;
use Tests\TestCase;

/**
 * Registrul modulelor: ce e pornit pentru o firmă (alegerea ei și dependențele),
 * meniul pe secțiuni, căutarea, ce e de rezolvat, datele sintetice, pagina principală,
 * bara de status și ce nu se poate configura (dependențe greșite, pagini cu aceeași
 * adresă sau scurtătură).
 *
 * @internal
 */
final class ModulesTest extends TestCase
{
    public function testAModuleIsOnWhenChosenAndEverythingItNeedsIsOn(): void
    {
        $all = $this->registry(null);
        $this->assertSame(['base', 'orders', 'plan', 'labels', 'log'], array_map(static fn (Module $m) => $m->id(), $all->enabled()));

        $chosen = $this->registry(['orders', 'labels', 'log']); // „plan” oprit: „labels” are nevoie de el
        $this->assertTrue($chosen->isEnabled('base'));          // nu poate fi oprit
        $this->assertTrue($chosen->isEnabled('orders'));
        $this->assertFalse($chosen->isEnabled('plan'));
        $this->assertFalse($chosen->isEnabled('labels'));
        $this->assertFalse($chosen->isEnabled('nu-exista'));
        $this->assertSame(['base', 'orders', 'log'], array_map(static fn (Module $m) => $m->id(), $chosen->enabled()));
    }

    public function testMenuSearchAttentionHomeAndStatusBarComeOnlyFromModulesThatAreOn(): void
    {
        $all = $this->registry(null);
        $this->assertSame(['orders', 'plan', 'log', 'settings'], self::urls($all->menu())); // pe secțiuni, apoi după loc, nu după config
        $this->assertSame([NothingFound::class], $all->searchSources());
        $this->assertSame([NothingToSolve::class], $all->attentionSources());
        $this->assertSame([FillsOrders::class, FillsPlan::class], $all->syntheticSources()); // în ordinea din config: întâi ce e nevoie
        $this->assertSame('plan::dashboard', $all->home());
        $this->assertSame(['plan'], $all->statusProviders());

        $noPlan = $this->registry(['orders', 'log']);
        $this->assertSame(['orders', 'log', 'settings'], self::urls($noPlan->menu()));
        $this->assertSame([NothingFound::class], $noPlan->searchSources());
        $this->assertSame([], $noPlan->attentionSources());
        $this->assertSame([FillsOrders::class], $noPlan->syntheticSources());
        $this->assertNull($noPlan->home());
        $this->assertSame([], $noPlan->statusProviders());

        $this->assertSame([], $this->registry(['log'])->searchSources());
    }

    public function testConfigurationMistakesAreCaughtAtStart(): void
    {
        foreach ([
            'de două ori'   => [self::module('a'), self::module('a')],
            'care nu e în'  => [self::module('a', requires: ['lipsa'])],
            'în cerc'       => [self::module('a', requires: ['b']), self::module('b', requires: ['a'])],
            'a două module' => [self::module('a', menu: [new MenuItem(Area::Transport, 'x', 'X', '')]), self::module('b', menu: [new MenuItem(Area::Transport, 'x', 'Y', '')])],
            'de două pagini' => [self::module('a', menu: [new MenuItem(Area::Transport, 'x', 'X', '', key: 'x'), new MenuItem(Area::Transport, 'y', 'Y', '', key: 'x')])],
        ] as $message => $modules) {
            try {
                new Modules($modules, static fn () => null);
                $this->fail("Trebuia să oprească: {$message}");
            } catch (LogicException $e) {
                $this->assertStringContainsString($message, $e->getMessage());
            }
        }
    }

    public function testTheRealModulesAreWiredAndOwnTheirTables(): void
    {
        $modules = app(Modules::class);
        $this->assertSame(['platform', 'inbound', 'warehouse', 'orders', 'planning', 'fleet', 'labels', 'etransport', 'shipping', 'loading', 'history'], array_map(static fn (Module $m) => $m->id(), $modules->all()));

        $paths = array_map(static fn (string $p) => substr($p, strlen(base_path()) + 1), $modules->migrationPaths(database_path('migrations/tenant')));
        $this->assertSame(['database/migrations/tenant', 'app/Modules/Inbound/migrations', 'app/Modules/Warehouse/migrations', 'app/Modules/Orders/migrations', 'app/Modules/Planning/migrations', 'app/Modules/Labels/migrations', 'app/Modules/Shipping/migrations', 'app/Modules/Loading/migrations', 'app/Modules/History/migrations'], $paths);
        $this->assertSame($modules->migrationPaths(database_path('migrations/tenant')), config('tenancy.migration_parameters.--path'));
    }

    /** @param list<string>|null $chosen */
    private function registry(?array $chosen): Modules
    {
        return new Modules([
            self::module('base', optional: false, menu: [new MenuItem(Area::Administration, 'settings', 'Setări', '')]),
            self::module('orders', menu: [new MenuItem(Area::Transport, 'orders', 'Comenzi', '', 10, key: 'c')], sources: ['search' => [NothingFound::class], 'synthetic' => [FillsOrders::class]]),
            self::module('plan', requires: ['orders'], menu: [new MenuItem(Area::Transport, 'plan', 'Plan', '', 20)], status: ['plan'], home: 'plan::dashboard', sources: ['attention' => [NothingToSolve::class], 'synthetic' => [FillsPlan::class]]),
            self::module('labels', requires: ['plan']),
            self::module('log', menu: [new MenuItem(Area::Transport, 'log', 'Istoric', '', 50)]),
        ], static fn () => $chosen);
    }

    /**
     * @param list<MenuItem> $items
     *
     * @return list<string>
     */
    private static function urls(array $items): array
    {
        return array_map(static fn (MenuItem $i) => $i->url, $items);
    }

    /**
     * @param list<string>                      $requires
     * @param list<MenuItem>                    $menu
     * @param list<string>                      $status
     * @param array<string, list<class-string>> $sources search / attention / synthetic → clasele lor
     */
    private static function module(string $id, array $requires = [], bool $optional = true, array $menu = [], array $status = [], ?string $home = null, array $sources = []): Module
    {
        return new class ($id, $requires, $optional, $menu, $status, $home, $sources) extends Module {
            /**
             * @param list<string>                      $needs
             * @param list<MenuItem>                    $items
             * @param list<string>                      $status
             * @param array<string, list<class-string>> $sources
             */
            public function __construct(private string $key, private array $needs, private bool $canStop, private array $items, private array $status, private ?string $start, private array $sources)
            {
            }

            public function search(): array
            {
                return $this->sources['search'] ?? [];
            }

            public function attention(): array
            {
                return $this->sources['attention'] ?? [];
            }

            public function synthetic(): array
            {
                return $this->sources['synthetic'] ?? [];
            }

            public function id(): string
            {
                return $this->key;
            }

            public function title(): string
            {
                return ucfirst($this->key);
            }

            public function requires(): array
            {
                return $this->needs;
            }

            public function optional(): bool
            {
                return $this->canStop;
            }

            public function menu(): array
            {
                return $this->items;
            }

            public function statusBar(): array
            {
                return $this->status;
            }

            public function home(): ?string
            {
                return $this->start;
            }
        };
    }
}

/** O sursă de căutare care nu găsește nimic: pentru registru contează doar că e declarată. */
final class NothingFound implements SearchSource
{
    public function title(): string
    {
        return 'Nimic';
    }

    public function find(string $query, int $limit): array
    {
        return [];
    }
}

/** Nimic de rezolvat: pentru registru contează doar că e declarată. */
final class NothingToSolve implements AttentionSource
{
    public function items(): array
    {
        return [];
    }
}

/** Datele sintetice ale modulului „orders” din registrul de test (nu face nimic). */
final class FillsOrders implements SyntheticSource
{
    public function receive(Timeline $timeline): ?string
    {
        return null;
    }

    public function operate(Timeline $timeline): ?string
    {
        return null;
    }
}

/** Datele sintetice ale modulului „plan” din registrul de test (nu face nimic). */
final class FillsPlan implements SyntheticSource
{
    public function receive(Timeline $timeline): ?string
    {
        return null;
    }

    public function operate(Timeline $timeline): ?string
    {
        return null;
    }
}
