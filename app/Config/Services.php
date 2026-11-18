<?php

namespace Config;

use App\Appearance\Appearance;
use App\Infrastructure\CiHttpClient;
use App\Infrastructure\CiUrlGenerator;
use App\Infrastructure\DbFleetRepository;
use App\Infrastructure\DbLabelOverrideRepository;
use App\Infrastructure\DbOrderRepository;
use App\Infrastructure\DbPlanRepository;
use App\Infrastructure\DbRoadCache;
use App\Infrastructure\DbSettingsRepository;
use App\Infrastructure\LogoFiles;
use CodeIgniter\Config\BaseService;
use CodeIgniter\Database\BaseConnection;
use Tms\Demo\OrderSimulator;
use Tms\ETransport\TripDeclarations;
use Tms\Labels\ParcelLabels;
use Tms\Planning\PlanService;
use Tms\Routing\OsrmRoads;
use Tms\Routing\RoadNetwork;
use Tms\Shared\Clock;
use Tms\Shared\SystemClock;

/**
 * Singurul loc unde nucleul (Tms\) se leagă de CodeIgniter: aici alegem
 * implementările interfețelor (baza de date, serverul de rutare, ceasul).
 *
 * În teste se pot înlocui cu Services::injectMock('clock', new FixedClock(...)).
 */
class Services extends BaseService
{
    public static function clock(bool $getShared = true): Clock
    {
        if ($getShared) {
            return static::getSharedInstance('clock');
        }

        return new SystemClock();
    }

    /** Distanțele și drumurile reale (serverul OSRM, cu cache în baza de date). */
    public static function roads(?BaseConnection $db = null, bool $getShared = false): RoadNetwork
    {
        if ($getShared) {
            return static::getSharedInstance('roads', $db);
        }

        return new OsrmRoads(
            (string) env('routing.osrmUrl', 'http://localhost:5050'),
            new CiHttpClient(),
            new DbRoadCache($db ?? Database::connect()),
            static::clock(),
        );
    }

    /**
     * Planificarea zilei. Câte un obiect nou la fiecare apel: planul se
     * calculează din nou, la fel ca până acum.
     */
    public static function planService(?BaseConnection $db = null, bool $getShared = false): PlanService
    {
        if ($getShared) {
            return static::getSharedInstance('planService', $db);
        }
        $db ??= Database::connect();

        return new PlanService(
            new DbOrderRepository($db),
            new DbFleetRepository($db),
            new DbSettingsRepository($db),
            new DbPlanRepository($db),
            static::roads($db),
            static::clock(),
        );
    }

    /**
     * Foile pentru colete. Folosește planificarea dată (de ex. cea deja
     * calculată în cererea curentă) sau una nouă.
     */
    public static function parcelLabels(?PlanService $planning = null, ?BaseConnection $db = null, bool $getShared = false): ParcelLabels
    {
        if ($getShared) {
            return static::getSharedInstance('parcelLabels', $planning, $db);
        }
        $db ??= Database::connect();

        return new ParcelLabels(
            $planning ?? static::planService($db),
            new DbOrderRepository($db),
            new DbLabelOverrideRepository($db),
            new CiUrlGenerator(),
            static::clock(),
        );
    }

    /** Declarațiile e-Transport pentru cursele din planul de azi. */
    public static function tripDeclarations(?PlanService $planning = null, bool $getShared = false): TripDeclarations
    {
        if ($getShared) {
            return static::getSharedInstance('tripDeclarations', $planning);
        }

        return new TripDeclarations($planning ?? static::planService());
    }

    /** Comenzi simulate (doar pentru demo). */
    public static function orderSimulator(?BaseConnection $db = null, bool $getShared = false): OrderSimulator
    {
        if ($getShared) {
            return static::getSharedInstance('orderSimulator', $db);
        }
        $db ??= Database::connect();

        return new OrderSimulator(new DbOrderRepository($db), static::planService($db), static::clock());
    }

    public static function logoFiles(bool $getShared = true): LogoFiles
    {
        if ($getShared) {
            return static::getSharedInstance('logoFiles');
        }

        return new LogoFiles();
    }

    /** Aspectul aplicației (tema din pagina Aspect). Comun pe cerere: îl citesc layout-ul și meniul. */
    public static function appearance(bool $getShared = true): Appearance
    {
        if ($getShared) {
            return static::getSharedInstance('appearance');
        }

        return new Appearance(new DbSettingsRepository(Database::connect(), 'appearance'));
    }
}
