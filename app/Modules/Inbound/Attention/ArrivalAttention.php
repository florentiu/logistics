<?php

namespace App\Modules\Inbound\Attention;

use App\Attention\Attention;
use App\Attention\AttentionSource;
use App\Attention\Severity;
use DateTimeImmutable;
use Tms\Inbound\Arrival;
use Tms\Inbound\ArrivalRepository;
use Tms\Inbound\ArrivalStatus;
use Tms\Inbound\InboundRules;
use Tms\Shared\Clock;

/**
 * Ce e de rezolvat la sosiri: camioanele întârziate (critic: rampa stă programată
 * degeaba), camioanele care așteaptă prea mult la poartă și diferențele de la recepție
 * încă nelămurite.
 */
final class ArrivalAttention implements AttentionSource
{
    public function __construct(private readonly ArrivalRepository $arrivals, private readonly InboundRules $rules, private readonly Clock $clock)
    {
    }

    public function items(): array
    {
        $now   = $this->clock->now();
        $today = $this->arrivals->ofDay($now->format('Y-m-d'));
        $items = [];
        $date  = $now->format('Y-m-d');

        $late = array_values(array_filter($today, fn (Arrival $a) => $a->minutesLate($now) > $this->rules->graceMinutes));
        if ($late !== []) {
            $first   = $late[0];
            $items[] = new Attention(
                'inbound.late',
                Severity::Critical,
                count($late) === 1 ? "{$first->number} întârzie {$first->minutesLate($now)} min" : count($late) . ' camioane întârziate',
                count($late) === 1
                    ? "{$first->supplier}, programat la {$first->expectedAt->format('H:i')}" . ($first->dock !== null ? " pe rampa {$first->dock}." : '.')
                    : 'Cel mai întârziat: ' . self::mostLate($late, $now) . '.',
                'inbound?' . http_build_query(['date' => $date, 'status' => ArrivalStatus::Scheduled->value]),
            );
        }

        $waiting = array_values(array_filter($today, fn (Arrival $a) => $a->minutesAtGate($now) >= $this->rules->gateWaitMinutes));
        if ($waiting !== []) {
            $items[] = new Attention(
                'inbound.gate',
                Severity::Warning,
                count($waiting) === 1 ? "Un camion așteaptă la poartă de {$waiting[0]->minutesAtGate($now)} min" : count($waiting) . ' camioane așteaptă la poartă',
                'Trimite-le la o rampă liberă.',
                'inbound?' . http_build_query(['date' => $date, 'status' => ArrivalStatus::AtGate->value]),
            );
        }

        $issues = $this->arrivals->withOpenIssues();
        if ($issues !== []) {
            $items[] = new Attention(
                'inbound.issues',
                Severity::Warning,
                count($issues) === 1 ? "Diferențe la recepția {$issues[0]->number}" : count($issues) . ' recepții cu diferențe',
                'Lipsuri, plusuri sau marfă deteriorată, de lămurit cu furnizorul; cea mai veche din ' . $issues[0]->receivedAt?->format('d.m') . '.',
                'inbound/issues',
            );
        }

        return $items;
    }

    /** @param non-empty-list<Arrival> $late */
    private static function mostLate(array $late, DateTimeImmutable $now): string
    {
        usort($late, static fn (Arrival $a, Arrival $b) => $b->minutesLate($now) <=> $a->minutesLate($now));

        return "{$late[0]->number}, {$late[0]->minutesLate($now)} min";
    }
}
