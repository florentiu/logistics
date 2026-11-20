<?php

namespace Tms\Orders;

use DateTimeImmutable;
use Tms\Geo\Point;

/**
 * O comandă primită: cine, unde și ce colete are.
 * Totalurile (kg, m³, colete, palet) se calculează o dată, la construire.
 */
final readonly class Order
{
    public float $kg;
    public float $m3;
    public int $parcels;
    public bool $hasPallet;

    /**
     * @param string                     $receivedAt Y-m-d H:i:s
     * @param list<Package>              $packages
     * @param list<array<string, mixed>> $lines      liniile de marfă: sku (codul produsului, pentru culegere), cn, name, qty, unit, netKg, grossKg, valueLei (e-Transport)
     * @param ?string                    $phone      telefonul de contact al livrării (din ERP; îl cer curierii)
     * @param ?string                    $email
     */
    public function __construct(
        public string $number,
        public string $receivedAt,
        public string $client,
        public ?string $clientCui,
        public ?string $street,
        public ?string $streetNo,
        public ?string $postalCode,
        public string $city,
        public string $county,
        public string $zone,
        public Point $point,
        public array $packages,
        public array $lines = [],
        public ?string $phone = null,
        public ?string $email = null,
    ) {
        $this->kg        = (float) array_sum(array_map(static fn (Package $p) => $p->kg, $packages));
        $this->m3        = array_sum(array_map(static fn (Package $p) => $p->volumeCm3(), $packages)) / 1e6;
        $this->parcels   = count($packages);
        $this->hasPallet = (bool) array_filter($packages, static fn (Package $p) => $p->isPallet());
    }

    /**
     * Din rândul tabelei de comenzi (vezi OrderRepository); packages și lines pot fi JSON.
     *
     * @param array<string, mixed> $row
     */
    public static function fromRow(array $row): self
    {
        return new self(
            number: $row['number'],
            receivedAt: $row['received_at'],
            client: $row['client'],
            clientCui: $row['client_cui'] ?? null,
            street: $row['street'] ?? null,
            streetNo: $row['street_no'] ?? null,
            postalCode: $row['postal_code'] ?? null,
            city: $row['city'],
            county: $row['county'],
            zone: $row['zone'],
            point: Point::of($row),
            packages: array_map(Package::fromArray(...), self::decode($row['packages'])),
            lines: isset($row['lines']) ? self::decode($row['lines']) : [],
            phone: isset($row['phone']) && $row['phone'] !== '' ? (string) $row['phone'] : null,
            email: isset($row['email']) && $row['email'] !== '' ? (string) $row['email'] : null,
        );
    }

    /**
     * Produsele de cules: liniile cu cod de produs (SKU) din ERP, cu cantitatea lor.
     * Liniile fără cod (comenzi vechi sau fără nomenclator) nu se culeg din depozit.
     *
     * @return list<array{sku: string, name: string, quantity: float}>
     */
    public function products(): array
    {
        $products = [];
        foreach ($this->lines as $line) {
            if (is_string($line['sku'] ?? null) && $line['sku'] !== '' && is_numeric($line['qty'] ?? null) && (float) $line['qty'] > 0) {
                $products[] = ['sku' => $line['sku'], 'name' => is_string($line['name'] ?? null) ? $line['name'] : $line['sku'], 'quantity' => (float) $line['qty']];
            }
        }

        return $products;
    }

    /** Ora primirii, pentru oameni: „14:05” azi, „ieri 14:05”, altfel „16.11 14:05”. */
    public function receivedLabel(DateTimeImmutable $now): string
    {
        $day    = substr($this->receivedAt, 0, 10);
        $prefix = match ($day) {
            $now->format('Y-m-d')                    => '',
            $now->modify('-1 day')->format('Y-m-d') => 'ieri ',
            default                                  => (new DateTimeImmutable($day))->format('d.m') . ' ',
        };

        return $prefix . substr($this->receivedAt, 11, 5);
    }

    /**
     * Forma din JSON-ul planului.
     *
     * @return array<string, mixed>
     */
    public function toArray(DateTimeImmutable $now): array
    {
        return [
            'id'         => $this->number,
            'receivedAt' => $this->receivedAt,
            'time'       => $this->receivedLabel($now),
            'client'     => $this->client,
            'clientCui'  => $this->clientCui,
            'street'     => $this->street,
            'streetNo'   => $this->streetNo,
            'postalCode' => $this->postalCode,
            'lines'      => $this->lines,
            'city'       => $this->city,
            'county'     => $this->county,
            'zone'       => $this->zone,
            'lat'        => $this->point->lat,
            'lng'        => $this->point->lng,
            'packages'   => array_map(static fn (Package $p) => $p->toArray(), $this->packages),
            'kg'         => $this->kg,
            'm3'         => $this->m3,
            'parcels'    => $this->parcels,
            'hasPallet'  => $this->hasPallet,
        ];
    }

    /**
     * @param array<mixed>|string $value
     * @return array<mixed>
     */
    private static function decode(array|string $value): array
    {
        return is_array($value) ? $value : (json_decode($value, true) ?? []);
    }
}
