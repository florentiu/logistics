<?php

namespace Tms\Settings;

use Tms\Geo\Locations;
use Tms\Transport\Method;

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

    /** Pragurile, costul pe km și tarifele pe colet: numere pozitive. */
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
        foreach ([Method::Platforma, Method::Curier] as $method) {
            $value = self::positive($this->in['rates'][$method->value]['perParcel'] ?? null);
            if ($value === null) {
                $this->errors["{$method->value}.perParcel"] = self::POSITIVE;
            } else {
                $this->out['rates'][$method->value]['perParcel'] = $value;
            }
        }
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

    /** Pentru fiecare zonă, pe unde pleacă comenzile mici. */
    private function checkZones(): void
    {
        foreach (array_keys(Locations::ZONES) as $zone) {
            $value = $this->in['smallByZone'][$zone] ?? null;
            if (in_array($value, [Method::Platforma->value, Method::Curier->value], true)) {
                $this->out['smallByZone'][$zone] = $value;
            } else {
                $this->errors["small:{$zone}"] = 'Alege platforma sau curierul.';
            }
        }
    }

    private static function positive(mixed $value): ?float
    {
        return is_numeric($value) && (float) $value >= 0 ? (float) $value : null;
    }
}
