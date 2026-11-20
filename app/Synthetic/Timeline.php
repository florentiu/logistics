<?php

namespace App\Synthetic;

use App\Models\User;
use Closure;
use DateTimeImmutable;
use Illuminate\Contracts\Auth\Factory as Auth;
use Illuminate\Contracts\Container\Container;
use Random\Engine\Mt19937;
use Random\Randomizer;
use Tms\Shared\Clock;
use Tms\Shared\FixedClock;

/**
 * Cronologia unei rulări a datelor sintetice: intervalul nou (from, until], ziua de
 * început a datelor sintetice ale firmei (since), întâmplarea (aceeași la fiecare rulare,
 * pentru aceeași firmă) și „mâna” dispecerului care lucrează în aplicație.
 */
final readonly class Timeline
{
    public function __construct(
        public DateTimeImmutable $from,   // exclusiv: până aici datele există deja
        public DateTimeImmutable $until,  // inclusiv: momentul până la care se aduce firma
        public DateTimeImmutable $since,  // începutul datelor sintetice ale firmei (prima rulare); la sursele mărfii, mai devreme
        private string $seed,
        private Container $app,
        private ?User $actor,
    ) {
    }

    /** E momentul $at în intervalul nou? */
    public function covers(DateTimeImmutable $at): bool
    {
        return $at > $this->from && $at <= $this->until;
    }

    /**
     * Zilele atinse de intervalul nou, la ora 00:00, în ordine.
     *
     * @return list<DateTimeImmutable>
     */
    public function days(): array
    {
        $days = [];
        for ($day = $this->from->setTime(0, 0); $day <= $this->until; $day = $day->modify('+1 day')) {
            $days[] = $day;
        }

        return $days;
    }

    /**
     * Întâmplarea pentru un lucru anume („orders|2026-11-19”, „shipment|CMD-30001”): aceeași
     * la fiecare rulare, ca o zi completată în două rulări să fie aceeași cu una completată
     * într-una singură.
     */
    public function random(string $scope): Randomizer
    {
        return new Randomizer(new Mt19937(crc32("{$this->seed}|{$scope}")));
    }

    /**
     * Face $work ca și cum ar fi ora $at: ceasul aplicației oprit atunci și, dacă e o
     * acțiune din aplicație, dispecerul autentificat (în istoric apare numele lui; altfel
     * „Sistem”, ca la ce vine de la transportatori). Serviciile se iau din container în
     * $work, ca să primească ceasul acesta. După, ceasul și utilizatorul revin.
     *
     * @template T
     *
     * @param Closure(Container): T $work
     *
     * @return T
     */
    public function at(DateTimeImmutable $at, Closure $work, bool $byDispatcher = true): mixed
    {
        $clock = $this->app->make(Clock::class);
        $guard = $this->app->make(Auth::class)->guard();
        $actor = $byDispatcher ? $this->actor : null;
        $this->app->instance(Clock::class, new FixedClock($at));
        if ($actor !== null) {
            $guard->setUser($actor);
        }
        try {
            return $work($this->app);
        } finally {
            $this->app->instance(Clock::class, $clock);
            if ($actor !== null && method_exists($guard, 'forgetUser')) {
                $guard->forgetUser();
            }
        }
    }
}
