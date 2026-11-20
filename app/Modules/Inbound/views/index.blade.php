@php
  /**
   * @var list<\Tms\Inbound\Arrival> $arrivals sosirile zilei, după filtre
   * @var int                        $total    câte are ziua, fără filtre
   * @var array<string, int>         $counts   stare → câte sosiri are ziua
   * @var \Tms\Inbound\InboundRules  $rules
   * @var DateTimeImmutable          $now
   * @var array<string, string>      $filters
   */
  use Tms\Inbound\ArrivalStatus;

  $link = static fn (?string $s) => url('inbound?' . http_build_query(array_filter(['date' => $filters['date'], 'status' => $s, 'q' => $filters['q']])));
@endphp
@extends('layouts.admin')

@section('content')
<div class="inbound-page" data-module="inbound">
  {{-- Stările zilei: câte sosiri are fiecare --}}
  <nav class="status-menu tms-card" aria-label="Stările sosirilor">
    <a href="{{ $link(null) }}" @class(['status-menu-item', 'active' => $filters['status'] === '']) aria-current="{{ $filters['status'] === '' ? 'page' : 'false' }}">
      <span>Toate</span><span class="status-menu-count">{{ $total }}</span>
    </a>
    @foreach (ArrivalStatus::cases() as $s)
      <a href="{{ $link($s->value) }}" @class(['status-menu-item', "is-{$s->tone()}" => $s->tone() !== '', 'active' => $filters['status'] === $s->value, 'is-empty' => $counts[$s->value] === 0]) aria-current="{{ $filters['status'] === $s->value ? 'page' : 'false' }}">
        <span class="statusbar-dot" aria-hidden="true"></span>
        <span>{{ $s->title() }}</span>
        <span class="status-menu-count">{{ $counts[$s->value] }}</span>
      </a>
    @endforeach
  </nav>

  <div class="inbound-main">
    <div class="page-toolbar">
      <form method="get" action="{{ url('inbound') }}" class="d-flex flex-wrap gap-2" data-ref="filters">
        <input type="date" name="date" value="{{ $filters['date'] }}" class="form-control form-control-sm" aria-label="Ziua">
        @if ($filters['status'] !== '')<input type="hidden" name="status" value="{{ $filters['status'] }}">@endif
        <input type="search" name="q" value="{{ $filters['q'] }}" class="form-control form-control-sm" placeholder="Caută avizul, furnizorul sau numărul auto" aria-label="Caută">
        <button type="submit" class="btn btn-sm btn-outline-secondary">Caută</button>
      </form>
      <span class="ms-auto small text-body-secondary">{{ count($arrivals) }} din {{ $total }} · rampele 1–{{ $rules->docks }}</span>
    </div>

    <div class="tms-card table-scroll">
      <table class="table table-hover align-middle tms-table inbound-table">
        <thead>
          <tr>
            <th>Programată</th>
            <th>Aviz</th>
            <th>Furnizor</th>
            <th>Nr. auto</th>
            <th class="num">Rampa</th>
            <th class="num">Produse</th>
            <th>Stare</th>
            <th></th>
          </tr>
        </thead>
        <tbody>
          @forelse ($arrivals as $a)
            @php
              $late    = $a->minutesLate($now);
              $waiting = $a->minutesAtGate($now);
              [$tone, $state] = match (true) {
                  $late > $rules->graceMinutes        => ['danger', "Întârzie {$late} min"],
                  $waiting >= $rules->gateWaitMinutes => ['warning', "La poartă de {$waiting} min"],
                  $a->hasOpenIssues()                 => ['danger', "{$a->status->title()} · cu diferențe"],
                  default                             => [$a->status->tone(), $a->status->title()],
              };
            @endphp
            <tr data-arrival="{{ $a->id }}" data-number="{{ $a->number }}" data-plate="{{ $a->plate }}" data-dock="{{ $a->dock }}">
              <td class="mono">{{ $a->expectedAt->format('H:i') }}–{{ $a->slotEnd()->format('H:i') }}</td>
              <td class="mono fw-medium">{{ $a->number }}</td>
              <td><span class="cell-clip" title="{{ $a->supplier }}">{{ $a->supplier }}</span></td>
              <td class="mono">{{ $a->plate ?? '—' }}</td>
              <td class="num">{{ $a->dock ?? '—' }}</td>
              <td class="num">{{ count($a->lines) }}</td>
              <td><span @class(['status-chip', "is-{$tone}" => $tone !== ''])><span class="statusbar-dot" aria-hidden="true"></span>{{ $state }}</span></td>
              <td class="text-end">
                @switch ($a->status)
                  @case (ArrivalStatus::Scheduled)
                    <div class="d-inline-flex gap-1">
                      <button type="button" class="btn btn-sm btn-outline-secondary" data-action="check-in">A sosit</button>
                      <div class="dropdown">
                        <button type="button" class="btn btn-sm btn-outline-secondary icon-btn" data-bs-toggle="dropdown" data-bs-popper-config='{"strategy":"fixed"}' aria-expanded="false" aria-label="Mai mult pentru {{ $a->number }}">
                          <svg class="icon" viewBox="0 0 24 24"><circle cx="5" cy="12" r="1"/><circle cx="12" cy="12" r="1"/><circle cx="19" cy="12" r="1"/></svg>
                        </button>
                        <ul class="dropdown-menu dropdown-menu-end">
                          <li><button type="button" class="dropdown-item" data-action="cancel">Anulează avizul</button></li>
                        </ul>
                      </div>
                    </div>
                    @break
                  @case (ArrivalStatus::AtGate)
                    <button type="button" class="btn btn-sm btn-outline-secondary" data-action="dock">La rampă</button>
                    @break
                  @case (ArrivalStatus::Unloading)
                    <a class="btn btn-sm btn-primary" href="{{ url("inbound/receive/{$a->id}") }}">Recepție</a>
                    @break
                  @case (ArrivalStatus::Received)
                    <button type="button" class="btn btn-sm btn-outline-secondary" data-action="depart">A plecat</button>
                    @break
                  @default
                    <a class="btn btn-sm btn-outline-secondary" href="{{ url("inbound/receive/{$a->id}") }}">Detalii</a>
                @endswitch
              </td>
            </tr>
          @empty
            <tr><td colspan="8" class="text-center cell-muted py-4">
              {{ $total === 0 ? 'Niciun aviz pentru ziua aleasă. Avizele vin de la furnizori, prin ERP.' : 'Nicio sosire pentru filtrele alese.' }}
            </td></tr>
          @endforelse
        </tbody>
      </table>
    </div>
  </div>

  @include('inbound::modal', ['docks' => $rules->dockNumbers()])
</div>
@endsection
