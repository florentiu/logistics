<?php

namespace App\Modules\Shipping\Attention;

use App\Attention\Attention;
use App\Attention\AttentionSource;
use App\Attention\Severity;
use DateTimeImmutable;
use Illuminate\Database\ConnectionInterface;
use Tms\Shared\Clock;
use Tms\Shipping\ShipmentStatus;

/**
 * Ce e de rezolvat la expedieri: problemele raportate de transportatori, expedierile
 * din zilele trecute rămase fără AWB, cele pe drum de la care nu mai vine nicio veste
 * și retururile din ultimele zile.
 */
final class ShipmentAttention implements AttentionSource
{
    /** După câte zile fără nicio stare nouă o expediere pe drum e „fără veste”. */
    private const SILENT_DAYS = 3;

    /** Cât timp rămâne un retur în listă (zile). */
    private const RETURNED_DAYS = 3;

    public function __construct(private readonly ConnectionInterface $db, private readonly Clock $clock)
    {
    }

    public function items(): array
    {
        $now   = $this->clock->now();
        $items = [];

        $issues = $this->count([ShipmentStatus::Issue]);
        if ($issues > 0) {
            $last    = $this->lastIssue();
            $items[] = new Attention(
                'shipping.issue',
                Severity::Critical,
                $issues === 1 ? 'O expediere cu problemă' : "{$issues} expedieri cu probleme",
                $last !== null ? "Ultima: {$last->note} ({$last->order_number})." : 'Raportate de transportator.',
                'shipments?status=' . ShipmentStatus::Issue->value,
            );
        }

        $unbooked = $this->db->table('shipments')->where('status', ShipmentStatus::Ready->value)->where('plan_date', '<', $now->format('Y-m-d'));
        $count    = (clone $unbooked)->count();
        if ($count > 0) {
            $oldest  = new DateTimeImmutable((string) (clone $unbooked)->min('plan_date'));
            $items[] = new Attention(
                'shipping.unbooked',
                Severity::Warning,
                $count === 1 ? 'O expediere fără AWB' : "{$count} expedieri fără AWB",
                'Din planurile zilelor trecute; cea mai veche din ' . $oldest->format('d.m') . '.',
                'shipments?status=' . ShipmentStatus::Ready->value,
            );
        }

        $silent = $this->count([ShipmentStatus::Booked, ShipmentStatus::HandedOver, ShipmentStatus::InTransit, ShipmentStatus::OutForDelivery], before: $now->modify('-' . self::SILENT_DAYS . ' days'));
        if ($silent > 0) {
            $items[] = new Attention(
                'shipping.silent',
                Severity::Warning,
                $silent === 1 ? 'O expediere fără veste de ' . self::SILENT_DAYS . ' zile' : "{$silent} expedieri fără veste de " . self::SILENT_DAYS . ' zile',
                'Pe drum, dar transportatorul n-a mai trimis nicio stare.',
                'shipments',
            );
        }

        $returned = $this->count([ShipmentStatus::Returned], after: $now->modify('-' . self::RETURNED_DAYS . ' days'));
        if ($returned > 0) {
            $items[] = new Attention(
                'shipping.returned',
                Severity::Info,
                $returned === 1 ? 'O expediere întoarsă' : "{$returned} expedieri întoarse",
                'În ultimele ' . self::RETURNED_DAYS . ' zile.',
                'shipments?status=' . ShipmentStatus::Returned->value,
            );
        }

        return $items;
    }

    /** @param list<ShipmentStatus> $statuses */
    private function count(array $statuses, ?DateTimeImmutable $before = null, ?DateTimeImmutable $after = null): int
    {
        $query = $this->db->table('shipments')->whereIn('status', array_map(static fn (ShipmentStatus $s) => $s->value, $statuses));
        if ($before !== null) {
            $query->where('updated_at', '<', $before->format('Y-m-d H:i:s'));
        }
        if ($after !== null) {
            $query->where('updated_at', '>=', $after->format('Y-m-d H:i:s'));
        }

        return $query->count();
    }

    /** Ultima problemă raportată: nota ei și comanda. */
    private function lastIssue(): ?object
    {
        return $this->db->table('shipment_events')
            ->join('shipments', 'shipments.id', '=', 'shipment_events.shipment_id')
            ->where('shipments.status', ShipmentStatus::Issue->value)
            ->where('shipment_events.status', ShipmentStatus::Issue->value)
            ->where('shipment_events.note', '!=', '')
            ->orderByDesc('shipment_events.at')
            ->first(['shipment_events.note', 'shipments.order_number']);
    }
}
