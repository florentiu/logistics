<?php

namespace Tms\Transport;

use LogicException;

/**
 * Transportatorii firmei, în ordinea din Setări (cel puțin unul). Tot de aici vin
 * cheile coloanelor din plan: neplanificat, flota, apoi fiecare transportator.
 */
final readonly class Carriers
{
    /** @param list<Carrier> $list */
    public function __construct(public array $list)
    {
        if (! $list) {
            throw new LogicException('Firma are nevoie de cel puțin un transportator.');
        }
    }

    /** @param list<array<string, mixed>> $rows */
    public static function fromArray(array $rows): self
    {
        return new self(array_map(Carrier::fromArray(...), $rows));
    }

    public function find(string $id): ?Carrier
    {
        foreach ($this->list as $carrier) {
            if ($carrier->id === $id) {
                return $carrier;
            }
        }

        return null;
    }

    /** Transportatorul cu cheia dată; unul șters se arată după cheie. */
    public function get(string $id): Carrier
    {
        return $this->find($id) ?? Carrier::unknown($id);
    }

    public function first(): Carrier
    {
        return $this->list[0];
    }

    /** @return list<string> */
    public function ids(): array
    {
        return array_map(static fn (Carrier $c) => $c->id, $this->list);
    }

    /**
     * Cheile coloanelor din plan, în ordine: neplanificat, flota, apoi transportatorii.
     *
     * @return list<string>
     */
    public function lanes(): array
    {
        return [Method::Neplanificat->value, Method::Flota->value, ...$this->ids()];
    }

    /** Transportul după cheia salvată („flota”, „platforma” …). */
    public function transport(string $lane, string $reason): OrderTransport
    {
        $method = Method::tryFrom($lane);

        return $method !== null && $method !== Method::Curierat
            ? OrderTransport::by($method, $reason)
            : OrderTransport::byCarrier($this->get($lane), $reason);
    }

    /** E o cheie care se poate citi: o metodă sau un transportator (chiar și șters). */
    public static function isLane(string $lane): bool
    {
        return in_array($lane, [Method::Neplanificat->value, Method::Flota->value], true) || Carrier::isValidId($lane);
    }

    /** @return list<array{id: string, name: string, perParcel: int|float, integration: string, color: int, options?: array<string, int|string>}> */
    public function toArray(): array
    {
        return array_map(static fn (Carrier $c) => $c->toArray(), $this->list);
    }
}
