<?php

namespace Config;

use App\Infrastructure\DbFleetRepository;
use App\Infrastructure\DbOrderRepository;
use App\Infrastructure\DbPlanRepository;
use App\Infrastructure\DbSettingsRepository;
use App\Libraries\Routing;
use CodeIgniter\Config\BaseService;
use CodeIgniter\Database\BaseConnection;
use Tms\Planning\PlanService;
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

        return new Routing(null, $db ?? Database::connect());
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
}
