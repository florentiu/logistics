<?php

namespace Tms\Settings;

use DateTimeImmutable;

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
        // Transportatorii firmei (cel puțin unul): pe unde pleacă ce nu duce flota.
        // Cheile (id) sunt cele din plan și din datele salvate; numele se pot schimba.
        'carriers'       => [
            ['id' => 'platforma', 'name' => 'Platformă curierat', 'perParcel' => 18, 'integration' => 'manual', 'color' => 1], // lei pe colet
            ['id' => 'curier', 'name' => 'Curier', 'perParcel' => 16, 'integration' => 'manual', 'color' => 2],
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
        $carriers = self::carriersFrom($saved);
        unset($saved['carriers'], $saved['rates']); // o listă: nu se amestecă cu cea implicită
        $settings             = array_replace_recursive(self::DEFAULTS, $saved);
        $settings['carriers'] = $carriers;

        return new self(
            cutoff: $settings['cutoff'],
            planningEnd: $settings['planningEnd'],
            depot: Depot::locate($settings['depot']),
            rules: PlanningRules::fromSettings($settings),
            company: Company::fromArray($settings['company']),
        );
    }

    /**
     * Transportatorii salvați. Setările dinainte de transportatori aveau doar tarifele
     * („rates”) pentru platformă și curier: devin cei doi transportatori impliciți.
     *
     * @param array<string, mixed> $saved
     *
     * @return list<array<string, mixed>>
     */
    private static function carriersFrom(array $saved): array
    {
        if (is_array($saved['carriers'] ?? null) && $saved['carriers']) {
            return array_values(array_filter($saved['carriers'], static fn ($c) => is_array($c) && isset($c['id'], $c['name'])));
        }
        $carriers = self::DEFAULTS['carriers'];
        foreach ($carriers as &$carrier) {
            $rate = $saved['rates'][$carrier['id']]['perParcel'] ?? null;
            if (is_int($rate) || is_float($rate)) {
                $carrier['perParcel'] = $rate;
            }
        }

        return $carriers;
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
            'carriers'       => $rules->carriers->toArray(),
            'company'        => $this->company->toArray(),
            'smallByZone'    => $rules->smallByZone,
        ];
    }
}
