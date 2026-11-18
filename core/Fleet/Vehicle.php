<?php

namespace Tms\Fleet;

use JsonSerializable;

/** O mașină din flota proprie. Spațiul de încărcare e în cm. */
final readonly class Vehicle implements JsonSerializable
{
    public function __construct(
        public string $id,
        public string $plate,
        public string $type,
        public int $cargoL,
        public int $cargoW,
        public int $cargoH,
        public ?string $driver = null,
    ) {
    }

    /**
     * Din rândul tabelei de mașini (cargo_l, cargo_w, cargo_h în cm).
     *
     * @param array<string, mixed> $row
     */
    public static function fromRow(array $row): self
    {
        return new self(
            id: $row['id'],
            plate: $row['plate'],
            type: $row['type'],
            cargoL: (int) $row['cargo_l'],
            cargoW: (int) $row['cargo_w'],
            cargoH: (int) $row['cargo_h'],
            driver: $row['driver'] ?? null,
        );
    }

    public function capacityM3(): float
    {
        return $this->cargoL * $this->cargoW * $this->cargoH / 1e6;
    }

    /** @return array{id: string, plate: string, type: string, cargo: array{l: int, w: int, h: int}, driver: ?string} */
    public function toArray(): array
    {
        return [
            'id'     => $this->id,
            'plate'  => $this->plate,
            'type'   => $this->type,
            'cargo'  => ['l' => $this->cargoL, 'w' => $this->cargoW, 'h' => $this->cargoH],
            'driver' => $this->driver,
        ];
    }

    /** @return array<string, mixed> */
    public function jsonSerialize(): array
    {
        return $this->toArray();
    }
}
