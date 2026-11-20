@php
  /**
   * @var list<\Tms\Orders\Order>     $pending comenzile recente fără listă de culegere
   * @var list<\Tms\Warehouse\Pick>   $open    listele de cules, cele mai vechi întâi
   * @var list<\Tms\Warehouse\Pick>   $picked  culese, așteaptă încărcarea
   * @var list<int>                   $refill  listele cu lipsuri care se pot completa acum din stoc
   */
  use Tms\Shared\Quantity;
  use Tms\Warehouse\PickingService;
@endphp
@extends('layouts.admin')

@section('content')
<div class="picking-page" data-module="warehouse">
  <div class="page-toolbar">
    <span class="small text-body-secondary">
      @if ($pending === [])
        Toate comenzile din ultimele {{ PickingService::HORIZON_DAYS }} zile au listă de culegere.
      @else
        {{ count($pending) === 1 ? 'O comandă' : count($pending) . ' comenzi' }} fără listă de culegere (din ultimele {{ PickingService::HORIZON_DAYS }} zile)
      @endif
    </span>
    <span class="ms-auto d-flex gap-2">
      @if ($refill)
        <button type="button" class="btn btn-sm btn-outline-secondary" data-action="refill-all">Completează lipsurile ({{ count($refill) }})</button>
      @endif
      @if ($pending)
        <button type="button" class="btn btn-sm btn-primary" data-action="prepare">Fă listele de culegere</button>
      @endif
    </span>
  </div>

  <section class="tms-card picking-section">
    <header class="tms-card-head"><h2>De cules</h2><span class="caps ms-auto">{{ count($open) }}</span></header>
    <div class="table-scroll">
      <table class="table align-middle tms-table picking-table">
        <thead><tr><th>Comanda</th><th>Client</th><th>De pe rafturi</th><th>Făcută</th><th></th></tr></thead>
        <tbody>
          @forelse ($open as $pick)
            <tr data-pick="{{ $pick->id }}" data-order="{{ $pick->orderNumber }}"
                data-lines="{{ json_encode(array_map(static fn ($l) => ['sku' => $l->sku, 'name' => $l->name, 'unit' => $l->unit, 'quantity' => $l->quantity, 'location' => $l->location], $pick->lines)) }}">
              <td class="mono fw-medium">{{ $pick->orderNumber }}</td>
              <td>{{ $pick->client }}</td>
              <td>
                <ul class="pick-lines">
                  @foreach ($pick->lines as $line)
                    <li @class(['is-missing' => $line->isMissing()])>
                      <span class="mono pick-where">{{ $line->location ?? 'lipsă stoc' }}</span>
                      <span>{{ $line->name }}</span>
                      <span class="pick-qty">{{ Quantity::format($line->quantity) }} {{ $line->unit }}</span>
                    </li>
                  @endforeach
                </ul>
              </td>
              <td class="mono">{{ $pick->createdAt->format('d.m H:i') }}</td>
              <td class="text-end text-nowrap">
                @if (in_array($pick->id, $refill, true))
                  <button type="button" class="btn btn-sm btn-outline-secondary" data-action="refill" title="Marfa care lipsea a intrat între timp">Caută în stoc</button>
                @endif
                <button type="button" class="btn btn-sm btn-primary" data-action="pick">Culeasă</button>
              </td>
            </tr>
          @empty
            <tr><td colspan="5" class="text-center cell-muted py-4">Nicio listă de cules. Listele se fac din comenzile cu produse din depozit.</td></tr>
          @endforelse
        </tbody>
      </table>
    </div>
  </section>

  <section class="tms-card picking-section">
    <header class="tms-card-head"><h2>La expediere</h2><span class="caps ms-auto">{{ count($picked) }}</span></header>
    <div class="table-scroll">
      <table class="table align-middle tms-table picking-table">
        <thead><tr><th>Comanda</th><th>Client</th><th>Culeasă</th><th>Cine</th><th>Lipsuri</th><th></th></tr></thead>
        <tbody>
          @forelse ($picked as $pick)
            <tr data-pick="{{ $pick->id }}" data-order="{{ $pick->orderNumber }}">
              <td class="mono fw-medium">{{ $pick->orderNumber }}</td>
              <td>{{ $pick->client }}</td>
              <td class="mono">{{ $pick->pickedAt?->format('d.m H:i') }}</td>
              <td>{{ $pick->picker }}</td>
              <td>
                @if ($pick->isShort())
                  <span class="status-chip is-danger"><span class="statusbar-dot" aria-hidden="true"></span>incompletă</span>
                @else
                  <span class="cell-muted">—</span>
                @endif
              </td>
              <td class="text-end"><button type="button" class="btn btn-sm btn-outline-secondary" data-action="load">Încărcată</button></td>
            </tr>
          @empty
            <tr><td colspan="6" class="text-center cell-muted py-4">Nimic în zona de expediere.</td></tr>
          @endforelse
        </tbody>
      </table>
    </div>
  </section>

  @include('warehouse::modal', ['racks' => []])
</div>
@endsection
