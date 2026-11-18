<?php

namespace Tms\Settings;

/** Firma care folosește platforma, din Setări: apare pe foi, în e-Transport și în meniu. */
final readonly class Company
{
    /** CUI fără „RO”: 2–10 cifre (sau 13, pentru persoane fizice). */
    private const CUI = '/^(\d{2,10}|\d{13})$/';

    public function __construct(
        public string $name = '',
        public string $cui = '',
        public string $street = '',
        public string $number = '',
        public string $postalCode = '',
        public string $logoFile = '',
        public int $logoVersion = 0,
    ) {
    }

    /** @param array<string, mixed> $company */
    public static function fromArray(array $company): self
    {
        return new self(
            name: (string) ($company['name'] ?? ''),
            cui: (string) ($company['cui'] ?? ''),
            street: (string) ($company['street'] ?? ''),
            number: (string) ($company['number'] ?? ''),
            postalCode: (string) ($company['postalCode'] ?? ''),
            logoFile: (string) ($company['logoFile'] ?? ''),
            logoVersion: (int) ($company['logoVersion'] ?? 0),
        );
    }

    public static function isValidCui(string $cui): bool
    {
        return (bool) preg_match(self::CUI, $cui);
    }

    public function hasLogo(): bool
    {
        return $this->logoFile !== '';
    }

    /** Aceeași firmă, cu alt logo ($file = '' → fără logo). $version schimbă adresa imaginii. */
    public function withLogo(string $file, int $version): self
    {
        return new self($this->name, $this->cui, $this->street, $this->number, $this->postalCode, $file, $version);
    }

    /** @return array{name: string, cui: string, street: string, number: string, postalCode: string, logoFile: string, logoVersion: int} */
    public function toArray(): array
    {
        return [
            'name'        => $this->name,
            'cui'         => $this->cui,
            'street'      => $this->street,
            'number'      => $this->number,
            'postalCode'  => $this->postalCode,
            'logoFile'    => $this->logoFile,
            'logoVersion' => $this->logoVersion,
        ];
    }
}
