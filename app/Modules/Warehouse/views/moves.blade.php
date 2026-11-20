@php
  /**
   * @var list<\Tms\Warehouse\StockMove> $moves mișcările zilei, cele mai noi întâi
   * @var string                         $date
   */
  use Tms\Shared\Quantity;
  use Tms\Warehouse\Location;
@endphp
@extends('layouts.admin')

@section('content')
<div class="moves-page" data-module="warehouse">
  <div class="page-toolbar">
    <form method="get" action="{{ url('warehouse/moves') }}" class="d-flex flex-wrap gap-2" data-ref="filters">
      <input type="date" name="date" value="{{ $date }}" class="form-control form-control-sm" aria-label="Ziua">
    </form>
    <span class="ms-auto small text-body-secondary">{{ count($moves) === 1 ? 'O mișcare' : count($moves) . ' mișcări' }}</span>
  </div>

  <div class="tms-card table-scroll">
    <table class="table align-middle tms-table moves-table">
      <thead>
        <tr>
          <th>Ora</th>
          <th>Ce</th>
          <th>Cod</th>
          <th>Produs</th>
          <th class="num">Cantitate</th>
          <th>De unde</th>
          <th>Unde</th>
          <th>Aviz / comandă</th>
          <th>Cine</th>
        </tr>
      </thead>
      <tbody>
        @forelse ($moves as $m)
          <tr>
            <td class="mono">{{ $m->at->format('H:i') }}</td>
            <td>{{ $m->kind->title() }}</td>
            <td class="mono">{{ $m->productCode }}</td>
            <td>{{ $m->productName }}</td>
            <td class="num">{{ Quantity::format($m->quantity) }} {{ $m->unit }}</td>
            <td class="mono">{{ $m->from !== null ? Location::titleOf($m->from) : '—' }}</td>
            <td class="mono">{{ Location::titleOf($m->to) }}</td>
            <td class="mono">{{ $m->reference !== '' ? $m->reference : '—' }}</td>
            <td>{{ $m->userName }}</td>
          </tr>
        @empty
          <tr><td colspan="9" class="text-center cell-muted py-4">Nicio mișcare de stoc în ziua aleasă.</td></tr>
        @endforelse
      </tbody>
    </table>
  </div>
</div>
@endsection
