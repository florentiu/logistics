<?php

namespace Tms\Transport;

/**
 * Un transportator prin care pleacă coletele (o platformă de curierat, un curier),
 * ales de firmă în Setări. Cheia lui (id) e cea din plan, din mutări și din planurile
 * confirmate („platforma”); de aceea nu se schimbă când se schimbă numele.
 */
final readonly class Carrier
{
    /** Cum se generează AWB-ul: de mână sau printr-o integrare (API) a transportatorului. */
    public const INTEGRATIONS = ['manual' => 'Manual (AWB scris de mână)', 'innoship' => 'Innoship (API)'];

    /** Câte culori de transportator are fiecare temă (--tms-carrier-1 … 6). */
    public const COLORS = 6;

    /**
     * @param int|float $perParcel lei pe colet, pentru costul estimat
     * @param int       $color     culoarea din temă (1 … COLORS)
     * @param array<string, int|string> $options ce cere integrarea, fără secrete (la Innoship: location, courierId, serviceId);
     *                                           cheia API stă criptată, separat (Tms\Shared\Secrets)
     */
    public function __construct(
        public string $id,
        public string $name,
        public int|float $perParcel,
        public string $integration = 'manual',
        public int $color = 1,
        public array $options = [],
    ) {
    }

    /** O cheie bună: litere mici, cifre și liniuță, cel mult 30, și nu a unei metode („flota”). */
    public static function isValidId(string $id): bool
    {
        return (bool) preg_match('/^[a-z0-9][a-z0-9-]{0,29}$/', $id) && Method::tryFrom($id) === null;
    }

    /** Un transportator care nu mai e în Setări (șters între timp): îl arătăm după cheie. */
    public static function unknown(string $id): self
    {
        return new self($id, $id, 0);
    }

    /** @param array<string, mixed> $row */
    public static function fromArray(array $row): self
    {
        $color = (int) ($row['color'] ?? 1);

        return new self(
            id: (string) $row['id'],
            name: (string) $row['name'],
            perParcel: is_int($row['perParcel'] ?? null) || is_float($row['perParcel'] ?? null) ? $row['perParcel'] : (float) ($row['perParcel'] ?? 0),
            integration: isset(self::INTEGRATIONS[$row['integration'] ?? '']) ? (string) $row['integration'] : 'manual',
            color: $color >= 1 && $color <= self::COLORS ? $color : 1,
            options: is_array($row['options'] ?? null) ? array_filter($row['options'], static fn ($v) => is_int($v) || is_string($v)) : [],
        );
    }

    /** Tokenul culorii lui din temă („carrier-2”). */
    public function colorToken(): string
    {
        return "carrier-{$this->color}";
    }

    /** @return array{id: string, name: string, perParcel: int|float, integration: string, color: int, options?: array<string, int|string>} */
    public function toArray(): array
    {
        $row = ['id' => $this->id, 'name' => $this->name, 'perParcel' => $this->perParcel, 'integration' => $this->integration, 'color' => $this->color];

        return $this->options ? $row + ['options' => $this->options] : $row; // fără opțiuni, forma de dinainte
    }

    /** Numele cheii API a transportatorului în Secrets. */
    public function secretKey(): string
    {
        return "carrier.{$this->id}.apiKey";
    }
}
