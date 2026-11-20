@php
  /**
   * @var \Illuminate\Pagination\LengthAwarePaginator $rows   expedierile paginii (array-uri, cu clientul comenzii)
   * @var array<string, int>                          $counts stare → câte expedieri
   * @var int                                         $total
   * @var ?\Tms\Shipping\ShipmentStatus               $status starea aleasă (null = toate)
   * @var \Tms\Transport\Carriers                     $carriers
   * @var array<string, bool>                         $automatic transportator → are integrare
   * @var array<string, string>                       $filters
   */
  use Tms\Shipping\ShipmentStatus;

  $fmt  = static fn ($n) => number_format((float) $n, 0, ',', '.');
  $link = static fn (?string $s) => url('shipments?' . http_build_query(array_filter(['status' => $s, 'q' => $filters['q'], 'carrier' => $filters['carrier']])));
@endphp
@extends('layouts.admin')

@section('content')
<div class="shipments-page" data-module="shipments">
  {{-- Meniul de stări: câte expedieri are fiecare stare --}}
  <nav class="status-menu tms-card" aria-label="Stările expedierilor">
    <a href="{{ $link(null) }}" @class(['status-menu-item', 'active' => $status === null]) @if ($status === null) aria-current="page" @endif>
      <span>Toate</span><span class="status-menu-count">{{ $fmt($total) }}</span>
    </a>
    @foreach (ShipmentStatus::cases() as $s)
      <a href="{{ $link($s->value) }}" @class(['status-menu-item', "is-{$s->tone()}" => $s->tone() !== '', 'active' => $status === $s, 'is-empty' => $counts[$s->value] === 0]) @if ($status === $s) aria-current="page" @endif>
        <span class="statusbar-dot" aria-hidden="true"></span>
        <span>{{ $s->menuTitle() }}</span>
        <span class="status-menu-count">{{ $fmt($counts[$s->value]) }}</span>
      </a>
    @endforeach
  </nav>

  <div class="shipments-main">
    <div class="page-toolbar">
      <form method="get" action="{{ url('shipments') }}" class="d-flex flex-wrap gap-2" data-ref="filters">
        @if ($filters['status'] !== '')<input type="hidden" name="status" value="{{ $filters['status'] }}">@endif
        <input type="search" name="q" value="{{ $filters['q'] }}" class="form-control form-control-sm" placeholder="Caută comanda, clientul sau AWB-ul" aria-label="Caută">
        <select name="carrier" class="form-select form-select-sm" aria-label="Transportator">
          <option value="">Toți transportatorii</option>
          @foreach ($carriers->list as $c)
            <option value="{{ $c->id }}" @selected($filters['carrier'] === $c->id)>{{ $c->name }}</option>
          @endforeach
        </select>
        <button type="submit" class="btn btn-sm btn-outline-secondary">Caută</button>
      </form>
      <span class="ms-auto small text-body-secondary">{{ $status?->menuTitle() ?? 'Toate expedierile' }} · {{ $fmt($rows->total()) }}</span>
      @if (in_array(true, $automatic, true))
        <button type="button" class="btn btn-sm btn-outline-secondary" data-action="track" title="Întreabă transportatorii cu integrare unde au ajuns coletele (se face și singur, la 15 minute)">Actualizează stările</button>
      @endif
    </div>

    <div class="tms-card table-scroll">
      <table class="table table-hover align-middle tms-table shipments-table">
        <thead>
          <tr>
            <th>Comanda</th>
            <th>Client</th>
            <th>Localitate</th>
            <th>Transportator</th>
            <th class="num">Colete</th>
            <th>AWB</th>
            <th>Stare</th>
            <th>Actualizată</th>
            <th></th>
          </tr>
        </thead>
        <tbody>
          @forelse ($rows as $r)
            @php
              $s       = ShipmentStatus::tryFrom($r['status']) ?? ShipmentStatus::Cancelled;
              $carrier = $carriers->get($r['carrier_id']);
              $next    = array_values(array_filter($s->next(), static fn (ShipmentStatus $n) => $n !== ShipmentStatus::Booked));
            @endphp
            <tr data-shipment="{{ $r['id'] }}" data-order="{{ $r['order_number'] }}">
              <td class="mono fw-medium">{{ $r['order_number'] }}</td>
              <td><span class="cell-clip" title="{{ $r['client'] }}">{{ $r['client'] ?? '—' }}</span></td>
              <td><span class="cell-clip is-short" title="{{ $r['city'] ? "{$r['city']}, {$r['county']}" : '' }}">{{ $r['city'] ? "{$r['city']}, {$r['county']}" : '—' }}</span></td>
              <td><span class="badge method-badge lane-{{ $carrier->colorToken() }}">{{ $carrier->name }}</span></td>
              <td class="num">{{ $fmt($r['parcels']) }}</td>
              <td class="mono">
                @if ($r['awb'] && $r['tracking_url'])
                  <a href="{{ $r['tracking_url'] }}" target="_blank" rel="noopener" title="Urmărește la transportator">{{ $r['awb'] }}</a>
                @else
                  {{ $r['awb'] ?? '—' }}
                @endif
              </td>
              <td><span @class(['status-chip', "is-{$s->tone()}" => $s->tone() !== ''])><span class="statusbar-dot" aria-hidden="true"></span>{{ $s->title() }}</span></td>
              <td class="cell-muted" title="{{ substr($r['updated_at'], 0, 16) }}">{{ date('d.m H:i', strtotime($r['updated_at'])) }}</td>
              <td class="text-end">
                <div class="d-inline-flex gap-1">
                  @php $auto = $automatic[$r['carrier_id']] ?? false; @endphp
                  @if ($s === ShipmentStatus::Ready && $auto)
                    <button type="button" class="btn btn-sm btn-outline-secondary" data-action="generate" title="Generează AWB-ul prin integrarea transportatorului">Generează AWB</button>
                  @elseif ($s === ShipmentStatus::Ready)
                    <button type="button" class="btn btn-sm btn-outline-secondary" data-action="awb" title="Pune AWB-ul de la transportator">AWB</button>
                  @elseif ($auto && $r['awb'])
                    <a class="btn btn-sm btn-outline-secondary" href="{{ url("shipments/{$r['id']}/label") }}" target="_blank" title="Eticheta PDF de lipit pe colet">Etichetă</a>
                  @endif
                  <div class="dropdown">
                    <button type="button" class="btn btn-sm btn-outline-secondary icon-btn" data-bs-toggle="dropdown" data-bs-popper-config='{"strategy":"fixed"}' aria-expanded="false" aria-label="Mai mult pentru {{ $r['order_number'] }}">
                      <svg class="icon" viewBox="0 0 24 24"><circle cx="5" cy="12" r="1"/><circle cx="12" cy="12" r="1"/><circle cx="19" cy="12" r="1"/></svg>
                    </button>
                    <ul class="dropdown-menu dropdown-menu-end">
                      @if ($next)
                        <li><h6 class="dropdown-header">Treci în</h6></li>
                        @foreach ($next as $n)
                          <li><button type="button" class="dropdown-item" data-action="status" data-status="{{ $n->value }}" data-title="{{ $n === ShipmentStatus::Ready ? 'De expediat (AWB anulat)' : $n->title() }}">{{ $n === ShipmentStatus::Ready ? 'Anulează AWB-ul' : $n->title() }}</button></li>
                        @endforeach
                        <li><hr class="dropdown-divider"></li>
                      @endif
                      <li><button type="button" class="dropdown-item" data-action="events">Pașii expedierii</button></li>
                    </ul>
                  </div>
                </div>
              </td>
            </tr>
          @empty
            <tr><td colspan="9" class="text-center cell-muted py-4">
              @if ($total === 0)
                Nicio expediere încă. Apar aici când confirmi planul: câte una pentru fiecare comandă trimisă printr-un transportator.
              @else
                Nicio expediere pentru filtrele alese.
              @endif
            </td></tr>
          @endforelse
        </tbody>
      </table>
    </div>

    <div class="d-flex justify-content-end mt-3">{{ $rows->onEachSide(2)->links('pagination.tms') }}</div>
  </div>

  {{-- AWB, o stare nouă (cu notă) sau pașii unei expedieri --}}
  <div class="modal fade" tabindex="-1" data-ref="modal" aria-hidden="true">
    <div class="modal-dialog">
      <form class="modal-content" data-ref="modal-form">
        <div class="modal-header"><h2 class="modal-title fs-6" data-ref="modal-title"></h2><button type="button" class="btn-close" data-bs-dismiss="modal" aria-label="Închide"></button></div>
        <div class="modal-body" data-ref="modal-body"></div>
        <div class="modal-footer" data-ref="modal-footer">
          <button type="button" class="btn btn-sm btn-outline-secondary" data-bs-dismiss="modal">Renunță</button>
          <button type="submit" class="btn btn-sm btn-primary">Salvează</button>
        </div>
      </form>
    </div>
  </div>
</div>
@endsection
