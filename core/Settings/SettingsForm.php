<?php

namespace Tms\Settings;

use Tms\Geo\Locations;
use Tms\Transport\Carrier;

/**
 * Setările trimise din pagina Setări, verificate câmp cu câmp. Un câmp greșit
 * primește un mesaj și rămâne la valoarea implicită.
 */
final class SettingsForm
{
    private const TIME     = '/^([01]\d|2[0-3]):[0-5]\d$/';
    private const NUMBERS  = ['bigParcels', 'bigM3', 'maxRouteKm', 'maxDetourKm', 'maxDetourBigKm', 'costPerKm'];
    private const POSITIVE = 'Trebuie să fie un număr pozitiv.';

    /** @var array<string, mixed> setările curate, în forma din API */
    private array $out = Settings::DEFAULTS;

    /** @var array<string, string> câmp → ce nu e în regulă */
    private array $errors = [];

    /** @var array<string, string> cheia trimisă de pagină pentru un transportator nou („nou:1”) → cheia lui */
    private array $aliases = [];

    /** @param array<string, mixed> $in */
    private function __construct(private readonly array $in)
    {
    }

    /**
     * @param Settings $current setările de acum (logo-ul nu vine din formular, se păstrează)
     * @param array<string, mixed> $input câmp → valoare, cum vin din pagina Setări
     */
    public static function submit(array $input, Settings $current): self
    {
        $form = new self($input);
        $form->checkSchedule();
        $form->checkDepot();
        $form->checkNumbers();
        $form->checkCompany($current->company);
        $form->checkCarriers();
        $form->checkZones();

        return $form;
    }

    public function isValid(): bool
    {
        return ! $this->errors;
    }

    /** @return array<string, string> */
    public function errors(): array
    {
        return $this->errors;
    }

    public function settings(): Settings
    {
        return Settings::fromArray($this->out);
    }

    /** Ora limită și ora de confirmare: HH:MM, iar confirmarea după ora limită. */
    private function checkSchedule(): void
    {
        foreach (['cutoff', 'planningEnd'] as $key) {
            $value = $this->in[$key] ?? null;
            if (is_string($value) && preg_match(self::TIME, $value)) {
                $this->out[$key] = $value;
            } else {
                $this->errors[$key] = 'Ora nu e validă.';
            }
        }
        if (! isset($this->errors['cutoff']) && ! isset($this->errors['planningEnd']) && $this->out['planningEnd'] <= $this->out['cutoff']) {
            $this->errors['planningEnd'] = 'Trebuie să fie după ora limită pentru comenzi.';
        }
    }

    private function checkDepot(): void
    {
        if (in_array($this->in['depot'] ?? null, Locations::cityNames(), true)) {
            $this->out['depot'] = $this->in['depot'];
        } else {
            $this->errors['depot'] = 'Alege o localitate din listă.';
        }
    }

    /** Pragurile și costul pe km: numere pozitive. */
    private function checkNumbers(): void
    {
        foreach (self::NUMBERS as $key) {
            $value = self::positive($this->in[$key] ?? null);
            if ($value === null) {
                $this->errors[$key] = self::POSITIVE;
            } else {
                $this->out[$key] = $value;
            }
        }
    }

    /**
     * Transportatorii: cel puțin unul, fiecare cu nume, tarif pe colet, integrare și
     * culoare. Cheia se păstrează (e în plan și în datele salvate); unul nou o primește
     * din nume („Curier Rapid” → „curier-rapid”).
     */
    private function checkCarriers(): void
    {
        $rows = is_array($this->in['carriers'] ?? null) ? array_values($this->in['carriers']) : [];
        $out  = [];
        $ids  = [];
        foreach ($rows as $i => $row) {
            $row  = is_array($row) ? $row : [];
            $name = mb_substr(trim((string) ($row['name'] ?? '')), 0, 60);
            if ($name === '') {
                $this->errors["carriers.{$i}.name"] = 'Completează numele transportatorului.';
            }
            $rate = self::positive($row['perParcel'] ?? null);
            if ($rate === null) {
                $this->errors["carriers.{$i}.perParcel"] = self::POSITIVE;
            }
            $integration = (string) ($row['integration'] ?? 'manual');
            if (! isset(Carrier::INTEGRATIONS[$integration])) {
                $this->errors["carriers.{$i}.integration"] = 'Alege una dintre integrări.';
            }
            $sent  = is_string($row['id'] ?? null) ? $row['id'] : '';
            $id    = Carrier::isValidId($sent) && ! in_array($sent, $ids, true) ? $sent : self::idFrom($name, $ids);
            $ids[] = $id;
            if ($sent !== '' && $sent !== $id) {
                $this->aliases[$sent] = $id; // zonele pot trimite deja la el, după cheia din pagină
            }
            $color   = (int) ($row['color'] ?? 0);
            $carrier = ['id' => $id, 'name' => $name, 'perParcel' => $rate ?? 0, 'integration' => $integration, 'color' => $color >= 1 && $color <= Carrier::COLORS ? $color : ($i % Carrier::COLORS) + 1];
            $options = $integration === 'innoship' ? $this->innoshipOptions($i, is_array($row['options'] ?? null) ? $row['options'] : []) : [];
            $out[]   = $options ? $carrier + ['options' => $options] : $carrier;
        }
        if (! $out) {
            $this->errors['carriers'] = 'Adaugă cel puțin un transportator.';

            return;
        }
        $this->out['carriers'] = $out;
    }

    /**
     * Ce cere Innoship în afară de cheia API (care e secretă și se salvează separat):
     * locația (depozitul înregistrat în contul Innoship), opțional curierul și serviciul.
     *
     * @param array<array-key, mixed> $in
     *
     * @return array<string, int|string>
     */
    private function innoshipOptions(int $i, array $in): array
    {
        $location = mb_substr(trim((string) ($in['location'] ?? '')), 0, 50);
        if ($location === '') {
            $this->errors["carriers.{$i}.options.location"] = 'Completează locația din contul Innoship.';
        }
        $options = ['location' => $location, 'serviceId' => 1];
        foreach (['courierId', 'serviceId'] as $key) {
            $value = trim((string) ($in[$key] ?? ''));
            if ($value !== '' && ! ctype_digit($value)) {
                $this->errors["carriers.{$i}.options.{$key}"] = 'Trebuie să fie un număr întreg.';
            } elseif ($value !== '') {
                $options[$key] = (int) $value;
            }
        }

        return $options;
    }

    /**
     * O cheie nouă din nume: fără diacritice, litere mici și liniuțe, unică.
     *
     * @param list<string> $taken
     */
    private static function idFrom(string $name, array $taken): string
    {
        $ascii = strtr(mb_strtolower($name), ['ă' => 'a', 'â' => 'a', 'î' => 'i', 'ș' => 's', 'ş' => 's', 'ț' => 't', 'ţ' => 't']);
        $base  = substr(trim((string) preg_replace('/[^a-z0-9]+/', '-', $ascii), '-'), 0, 26) ?: 'transportator';
        $base  = Carrier::isValidId($base) ? $base : "t-{$base}";
        $id    = $base;
        for ($n = 2; in_array($id, $taken, true); $n++) {
            $id = "{$base}-{$n}";
        }

        return $id;
    }

    /** Datele firmei (pentru e-Transport); câmpurile goale se pot completa mai târziu. */
    private function checkCompany(Company $current): void
    {
        $in      = is_array($this->in['company'] ?? null) ? $this->in['company'] : [];
        $text    = static fn (mixed $value, int $max): string => mb_substr(trim((string) $value), 0, $max);
        $company = new Company(
            name: $text($in['name'] ?? '', 200),
            cui: preg_replace('/^RO/i', '', $text($in['cui'] ?? '', 15)),
            street: $text($in['street'] ?? '', 100),
            number: $text($in['number'] ?? '', 20),
            postalCode: $text($in['postalCode'] ?? '', 20),
            logoFile: $current->logoFile,
            logoVersion: $current->logoVersion,
        );
        $this->out['company'] = $company->toArray();

        if ($company->name === '') {
            $this->errors['company.name'] = 'Completează denumirea firmei.';
        }
        if ($company->cui !== '' && ! Company::isValidCui($company->cui)) {
            $this->errors['company.cui'] = 'CUI-ul are doar cifre (fără RO).';
        }
    }

    /** Pentru fiecare zonă, prin ce transportator pleacă comenzile mici. */
    private function checkZones(): void
    {
        $ids = array_column($this->out['carriers'], 'id');
        foreach (array_keys(Locations::ZONES) as $zone) {
            $value = $this->in['smallByZone'][$zone] ?? null;
            $value = is_string($value) ? ($this->aliases[$value] ?? $value) : $value;
            if (in_array($value, $ids, true)) {
                $this->out['smallByZone'][$zone] = $value;
            } else {
                $this->errors["small:{$zone}"] = 'Alege un transportator.';
            }
        }
    }

    private static function positive(mixed $value): ?float
    {
        return is_numeric($value) && (float) $value >= 0 ? (float) $value : null;
    }
}
