<?php

namespace Tms\History;

use DateTimeImmutable;
use Tms\Shared\Actor;

/**
 * O acțiune din istoric: când, cine, ce și pentru ce (comanda, coletul sau ziua).
 * Detaliile se scriu în momentul acțiunii (de exemplu numărul mașinii), ca
 * istoricul să rămână același și după ce se schimbă flota sau conturile.
 */
final readonly class Entry
{
    /** @param array<string, mixed> $details */
    public function __construct(
        public DateTimeImmutable $at,
        public Actor $actor,
        public Action $action,
        public string $subject,
        public array $details = [],
    ) {
    }

    /** Ce s-a întâmplat, pe scurt, pentru oameni. */
    public function description(): string
    {
        $d = $this->details;

        return match ($this->action) {
            Action::PlanMove         => self::text($d['from_label'] ?? null) . ' → ' . self::text($d['to_label'] ?? null),
            Action::PlanMovesCleared => 'Toate mutările zilei, înapoi la propunerea automată (' . self::count($d['count'] ?? 0, 'mutare', 'mutări') . ')',
            Action::PlanConfirmed    => self::count($d['orders'] ?? 0, 'comandă', 'comenzi') . ', ' . self::count($d['trips'] ?? 0, 'cursă', 'curse'),
            Action::LabelCorrected,
            Action::LabelReset       => implode('; ', array_map(self::change(...), is_array($d['fields'] ?? null) ? $d['fields'] : [])),
        };
    }

    /** @param array<string, mixed> $field */
    private static function change(array $field): string
    {
        $where = ($field['level'] ?? '') === 'comanda' ? ' (toată comanda)' : '';

        return self::text($field['label'] ?? null) . ': ' . self::text($field['from'] ?? null) . ' → ' . self::text($field['to'] ?? null) . $where;
    }

    private static function text(mixed $value): string
    {
        return is_scalar($value) && (string) $value !== '' ? (string) $value : '—';
    }

    private static function count(mixed $n, string $one, string $many): string
    {
        $n = is_numeric($n) ? (int) $n : 0;

        return $n . ' ' . ($n === 1 ? $one : $many);
    }
}
