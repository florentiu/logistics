<?php

namespace Tms\Inbound;

/**
 * Cum se primesc camioanele: câte rampe are depozitul, cât durează o programare, după
 * cât timp un camion programat e întârziat și după cât timp așteptarea la poartă e prea
 * lungă. (Deocamdată valorile implicite; urmează să se aleagă în Setări.)
 */
final readonly class InboundRules
{
    public const DEFAULTS = ['docks' => 4, 'slotMinutes' => 60, 'graceMinutes' => 15, 'gateWaitMinutes' => 30];

    public function __construct(
        public int $docks,
        public int $slotMinutes,
        public int $graceMinutes,
        public int $gateWaitMinutes,
    ) {
    }

    public static function defaults(): self
    {
        return new self(...self::DEFAULTS);
    }

    /** @return list<int> rampele, de la 1 */
    public function dockNumbers(): array
    {
        return range(1, $this->docks);
    }
}
