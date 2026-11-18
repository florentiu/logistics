<?php

namespace Tms\Planning;

use DateTimeImmutable;
use JsonSerializable;
use Tms\Fleet\Vehicle;
use Tms\Geo\Locations;
use Tms\Orders\Order;
use Tms\Settings\Settings;

/**
 * Planul unei zile, cum îl vede dispecerul: comenzile primite până la ora limită,
 * ce a hotărât planificarea (Plan), dacă s-a confirmat și ce trece pe mâine.
 */
final readonly class DayPlan implements JsonSerializable
{
    /**
     * @param string               $date     Y-m-d
     * @param string               $from     începutul ferestrei (Y-m-d H:i:s), inclusiv
     * @param string               $to       sfârșitul ferestrei (Y-m-d H:i:s), exclusiv
     * @param Settings      $settings setările cu care s-a calculat
     * @param list<Vehicle> $fleet
     * @param list<Order>   $tomorrow comenzile intrate după ora limită
     */
    public function __construct(
        public string $date,
        public string $from,
        public string $to,
        public Settings $settings,
        public array $fleet,
        public Plan $plan,
        public array $tomorrow,
        public ?DateTimeImmutable $confirmedAt,
        public int $movesCount,
        private DateTimeImmutable $now,
    ) {
    }

    public function isConfirmed(): bool
    {
        return $this->confirmedAt !== null;
    }

    /**
     * Forma din API (GET /api/plan).
     *
     * @return array<string, mixed>
     */
    public function toArray(): array
    {
        return [
            'planDate'    => $this->date,
            'window'      => ['from' => $this->from, 'to' => $this->to],
            'settings'    => $this->settings->toArray(),
            'fleet'       => array_map(static fn (Vehicle $v) => $v->toArray(), $this->fleet),
            'zones'       => Locations::ZONES,
            'confirmedAt' => $this->confirmedAt?->format(DATE_ATOM),
            'movesCount'  => $this->movesCount,
            ...$this->plan->toArray(),
            'tomorrow' => array_map(fn (Order $o) => $o->toArray($this->now), $this->tomorrow),
        ];
    }

    /** @return array<string, mixed> */
    public function jsonSerialize(): array
    {
        return $this->toArray();
    }
}
