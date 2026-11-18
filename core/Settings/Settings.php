<?php

namespace Tms\Settings;

use DateTimeImmutable;
use Tms\Transport\Method;

/**
 * Setările firmei: programul zilei, depozitul, regulile planificării și firma.
 * Se citesc peste valorile implicite (DEFAULTS), care dau și forma din API.
 */
final readonly class Settings
{
    public const DEFAULTS = [
        'cutoff'         => '16:00', // până la ora asta se primesc comenzile pentru planul zilei
        'planningEnd'    => '19:00', // până la ora asta trebuie confirmat planul
        'depot'          => Depot::DEFAULT,
        'bigParcels'     => 8,       // comandă mare de la ... cutii
        'bigM3'          => 0.6,     // ... sau de la ... m³ (sau dacă are palet)
        'maxRouteKm'     => 800,     // cursa unei mașini pe zi (dus-întors) nu trece automat de atât
        'maxDetourKm'    => 15,      // coletele mici la cel mult atâția km de drumul mașinii merg cu ea
        'maxDetourBigKm' => 60,      // comenzile mari intră pe o cursă pornită doar cu ocol de cel mult atât
        'costPerKm'      => 2.5,
        'rates'          => [
            'platforma' => ['perParcel' => 18], // lei pe colet
            'curier'    => ['perParcel' => 16],
        ],
        // Firma care declară în RO e-Transport și adresa depozitului (locul de plecare)
        'company' => [
            'name'        => '', // se completează în Setări
            'cui'         => '',
            'street'      => '',
            'number'      => '',
            'postalCode'  => '',
            'logoFile'    => '', // logo-ul firmei (încărcat din Setări), pus pe dube
            'logoVersion' => 0,
        ],
        'smallByZone' => [
            'bucuresti-ilfov'   => 'curier',
            'muntenia'          => 'platforma',
            'oltenia'           => 'platforma',
            'dobrogea'          => 'curier',
            'moldova'           => 'platforma',
            'transilvania'      => 'platforma',
            'banat'             => 'curier',
            'crisana-maramures' => 'curier',
        ],
    ];

    /**
     * @param string $cutoff      HH:MM, ora limită pentru comenzile zilei
     * @param string $planningEnd HH:MM, până când se confirmă planul
     */
    public function __construct(
        public string $cutoff,
        public string $planningEnd,
        public Depot $depot,
        public PlanningRules $rules,
        public Company $company,
    ) {
    }

    public static function defaults(): self
    {
        return self::fromArray([]);
    }

    /**
     * Setările salvate, peste valorile implicite. Cheile necunoscute (de exemplu
     * din versiuni vechi) se ignoră.
     *
     * @param array<string, mixed> $saved
     */
    public static function fromArray(array $saved): self
    {
        $settings = array_replace_recursive(self::DEFAULTS, $saved);

        return new self(
            cutoff: $settings['cutoff'],
            planningEnd: $settings['planningEnd'],
            depot: Depot::locate($settings['depot']),
            rules: PlanningRules::fromSettings($settings),
            company: Company::fromArray($settings['company']),
        );
    }

    /**
     * [început, sfârșit) pentru planul zilei $day: de ieri la ora limită până
     * în ziua aceea la ora limită.
     *
     * @return array{0: string, 1: string} Y-m-d H:i:s
     */
    public function windowFor(DateTimeImmutable $day): array
    {
        [$h, $m] = array_map('intval', explode(':', $this->cutoff));
        $to      = $day->setTime($h, $m);

        return [$to->modify('-1 day')->format('Y-m-d H:i:s'), $to->format('Y-m-d H:i:s')];
    }

    public function withCompany(Company $company): self
    {
        return new self($this->cutoff, $this->planningEnd, $this->depot, $this->rules, $company);
    }

    /**
     * Forma din API și din baza de date: cheile din DEFAULTS, în aceeași ordine.
     *
     * @return array<string, mixed>
     */
    public function toArray(): array
    {
        $rules = $this->rules;

        return [
            'cutoff'         => $this->cutoff,
            'planningEnd'    => $this->planningEnd,
            'depot'          => $this->depot->name,
            'bigParcels'     => $rules->bigParcels,
            'bigM3'          => $rules->bigM3,
            'maxRouteKm'     => $rules->maxRouteKm,
            'maxDetourKm'    => $rules->maxDetourKm,
            'maxDetourBigKm' => $rules->maxDetourBigKm,
            'costPerKm'      => $rules->costPerKm,
            'rates'          => array_map(static fn (int|float $rate) => ['perParcel' => $rate], $rules->ratePerParcel),
            'company'        => $this->company->toArray(),
            'smallByZone'    => array_map(static fn (Method $method) => $method->value, $rules->smallByZone),
        ];
    }
}
