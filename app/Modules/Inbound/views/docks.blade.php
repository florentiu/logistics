@php
  /**
   * @var list<\Tms\Inbound\Arrival> $arrivals sosirile zilei (fără cele anulate)
   * @var \Tms\Inbound\InboundRules  $rules
   * @var DateTimeImmutable          $start    începutul ferestrei (oră întreagă)
   * @var DateTimeImmutable          $end      sfârșitul ferestrei (oră întreagă)
   * @var DateTimeImmutable          $now
   * @var string                     $date
   */
  use Tms\Inbound\ArrivalStatus;

  $span  = max(1, $end->getTimestamp() - $start->getTimestamp());
  $x     = static fn (DateTimeImmutable $t) => round(max(0, min(1, ($t->getTimestamp() - $start->getTimestamp()) / $span)) * 100, 3);
  $hours = intdiv($span, 3600);
  $lanes = [];
  foreach ($arrivals as $a) {
      $lanes[$a->dock ?? 0][] = $a;
  }
  $isToday = $now->format('Y-m-d') === $date;
@endphp
@extends('layouts.admin')

@section('content')
<div class="docks-page" data-module="inbound">
  <div class="page-toolbar">
    <form method="get" action="{{ url('inbound/docks') }}" class="d-flex flex-wrap gap-2" data-ref="filters">
      <input type="date" name="date" value="{{ $date }}" class="form-control form-control-sm" aria-label="Ziua">
    </form>
    <span class="dock-legend">
      <span class="dock-key is-scheduled">Programată</span>
      <span class="dock-key is-late">Întârzie</span>
      <span class="dock-key is-at_gate">La poartă</span>
      <span class="dock-key is-unloading">În descărcare</span>
      <span class="dock-key is-done">Recepționată</span>
    </span>
    <span class="ms-auto small text-body-secondary">{{ count($arrivals) }} sosiri · {{ $start->format('H:i') }}–{{ $end->format('H:i') }}</span>
  </div>

  <div class="tms-card table-scroll">
    <div class="dock-board" style="--hours: {{ $hours }}">
      <div class="dock-row dock-hours" aria-hidden="true">
        <div class="dock-name"></div>
        <div class="dock-lane">
          @for ($h = 0; $h < $hours; $h++)
            <span style="left: {{ round($h / $hours * 100, 3) }}%">{{ $start->modify("+{$h} hours")->format('H:i') }}</span>
          @endfor
        </div>
      </div>
      @foreach ([...$rules->dockNumbers(), ...(isset($lanes[0]) ? [0] : [])] as $dock)
        <div class="dock-row">
          <div class="dock-name">{{ $dock === 0 ? 'Fără rampă' : "Rampa {$dock}" }}</div>
          <div class="dock-lane">
            @foreach ($lanes[$dock] ?? [] as $a)
              @php
                $state = match (true) {
                    $a->minutesLate($now) > $rules->graceMinutes => 'late',
                    in_array($a->status, [ArrivalStatus::Received, ArrivalStatus::Departed], true) => 'done',
                    default => $a->status->value,
                };
              @endphp
              <a class="dock-slot is-{{ $state }}" href="{{ url('inbound?' . http_build_query(['date' => $date, 'q' => $a->number])) }}"
                 style="left: {{ $x($a->expectedAt) }}%; width: {{ max(0.5, $x($a->slotEnd()) - $x($a->expectedAt)) }}%"
                 title="{{ $a->number }} · {{ $a->supplier }} · {{ $a->expectedAt->format('H:i') }}–{{ $a->slotEnd()->format('H:i') }} · {{ $a->status->title() }}">
                <strong class="mono">{{ $a->number }}</strong>
                <span>{{ $a->supplier }}</span>
              </a>
            @endforeach
            @if ($isToday && $now >= $start && $now <= $end)
              <span class="dock-now" style="left: {{ $x($now) }}%" aria-hidden="true"></span>
            @endif
          </div>
        </div>
      @endforeach
    </div>
  </div>
</div>
@endsection
