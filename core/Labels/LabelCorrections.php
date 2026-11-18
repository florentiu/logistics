<?php

namespace Tms\Labels;

use Tms\Shared\Clock;

/**
 * Corecturile de mână ale foilor: câmpurile de comandă se păstrează pentru toată
 * comanda, cele de colet doar pentru el (LabelOverrideRepository).
 */
final readonly class LabelCorrections
{
    public function __construct(private LabelOverrideRepository $overrides, private Clock $clock)
    {
    }

    /**
     * Foile unei comenzi, cu corecturile salvate.
     *
     * @param list<ParcelLabel> $labels
     *
     * @return list<ParcelLabel>
     */
    public function applyTo(array $labels): array
    {
        if (! $labels) {
            return [];
        }
        $order = $labels[0]->orderNumber();
        $saved = $this->overrides->find([$order, ...array_map(static fn (ParcelLabel $l) => $l->code(), $labels)]);

        return array_map(static fn (ParcelLabel $l) => $l->with(($saved[$order] ?? []) + ($saved[$l->code()] ?? [])), $labels);
    }

    /**
     * Salvează ce diferă de foaia automată, fiecare câmp pe nivelul lui.
     *
     * @param array<string, string> $values câmp → valoare (vezi CorrectionForm)
     */
    public function save(ParcelLabel $auto, array $values): void
    {
        $byLevel = [];
        foreach ($values as $key => $value) {
            $field = LabelField::tryFrom((string) $key);
            if ($field !== null && (string) $auto->get($field) !== (string) $value) {
                $byLevel[$field->level()->value][$key] = $value;
            }
        }

        foreach (LabelLevel::cases() as $level) {
            $key = $level->keyFor($auto);
            $this->overrides->delete([$key]);
            if (! empty($byLevel[$level->value])) {
                $this->overrides->insert($key, $byLevel[$level->value], $this->clock->now()->format('Y-m-d H:i:s'));
            }
        }
    }

    /** Șterge corecturile coletului $n și pe cele ale comenzii lui. */
    public function reset(string $order, int $n): void
    {
        $this->overrides->delete([$order, (string) new ParcelCode($order, $n)]);
    }

    /** @return list<string> comenzile și coletele care au corecturi */
    public function editedKeys(): array
    {
        return $this->overrides->keys();
    }
}
