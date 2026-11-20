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
            Action::PlanMove          => self::text($d['from_label'] ?? null) . ' → ' . self::text($d['to_label'] ?? null),
            Action::PlanMovesCleared  => 'Toate mutările zilei, înapoi la propunerea automată (' . self::count($d['count'] ?? 0, 'mutare', 'mutări') . ')',
            Action::PlanConfirmed     => self::count($d['orders'] ?? 0, 'comandă', 'comenzi') . ', ' . self::count($d['trips'] ?? 0, 'cursă', 'curse'),
            Action::LabelCorrected,
            Action::LabelReset        => implode('; ', array_map(self::change(...), is_array($d['fields'] ?? null) ? $d['fields'] : [])),
            Action::ShipmentsCreated  => 'Din planul confirmat: ' . self::count($d['count'] ?? 0, 'expediere', 'expedieri'),
            Action::ShipmentBooked    => self::text($d['carrier'] ?? null) . ' · AWB ' . self::text($d['awb'] ?? null),
            Action::ShipmentStatus    => self::text($d['from'] ?? null) . ' → ' . self::text($d['to'] ?? null) . (self::text($d['note'] ?? null) !== '—' ? ' · ' . self::text($d['note']) : ''),
            Action::ArrivalCheckedIn  => self::text($d['supplier'] ?? null) . ' · ' . self::text($d['plate'] ?? null),
            Action::ArrivalDocked     => 'Rampa ' . self::text($d['dock'] ?? null) . ' · ' . self::text($d['plate'] ?? null),
            Action::ArrivalReceived   => self::count($d['lines'] ?? 0, 'produs', 'produse') . ' · ' . (is_array($d['issues'] ?? null) && $d['issues'] ? implode('; ', array_map(self::text(...), $d['issues'])) : 'fără diferențe'),
            Action::ArrivalDeparted   => self::text($d['plate'] ?? null),
            Action::ArrivalCancelled  => self::text($d['supplier'] ?? null),
            Action::ArrivalResolved   => self::text($d['note'] ?? null),
            Action::StockPutaway      => self::text($d['name'] ?? null) . ': ' . self::text($d['quantity'] ?? null) . ' ' . self::text($d['unit'] ?? null) . ' → ' . self::text($d['to'] ?? null),
            Action::LocationBlocked   => self::text($d['reason'] ?? null),
            Action::LocationUnblocked => 'Era blocată: ' . self::text($d['reason'] ?? null),
            Action::PickDone          => self::count($d['lines'] ?? 0, 'produs cules', 'produse culese') . (is_array($d['short'] ?? null) && $d['short'] ? ' · lipsă: ' . implode(', ', array_map(self::text(...), $d['short'])) : ''),
            Action::PickRefilled      => is_array($d['missing'] ?? null) && $d['missing'] ? 'Încă lipsă: ' . implode(', ', array_map(self::text(...), $d['missing'])) : 'Toată din stoc',
            Action::PickLoaded        => self::text($d['client'] ?? null),
            Action::LoadDone          => self::count($d['orders'] ?? 0, 'comandă', 'comenzi') . ', ' . self::count($d['parcels'] ?? 0, 'colet', 'colete') . ' · planul din ' . self::day($d['plan'] ?? null),
        };
    }

    /** @param array<string, mixed> $field */
    private static function change(array $field): string
    {
        $where = ($field['level'] ?? '') === 'comanda' ? ' (toată comanda)' : '';

        return self::text($field['label'] ?? null) . ': ' . self::text($field['from'] ?? null) . ' → ' . self::text($field['to'] ?? null) . $where;
    }

    /** Ziua planului, pentru oameni: „19.11.2026”. */
    private static function day(mixed $value): string
    {
        return is_string($value) && preg_match('/^(\d{4})-(\d{2})-(\d{2})$/', $value, $m) ? "{$m[3]}.{$m[2]}.{$m[1]}" : self::text($value);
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
