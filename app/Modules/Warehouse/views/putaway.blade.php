@php
  /**
   * @var list<\Tms\Warehouse\StockItem>  $items       ce așteaptă în zona de recepție, cel mai vechi întâi
   * @var array<string, ?string>          $suggestions cod produs → raftul sugerat (null = niciun loc)
   * @var list<\Tms\Warehouse\Location>   $racks       rafturile neblocate
   */
  use Tms\Shared\Quantity;
@endphp
@extends('layouts.admin')

@section('content')
<div class="putaway-page" data-module="warehouse">
  <div class="page-toolbar">
    <span class="small text-body-secondary">{{ count($items) === 1 ? 'Un produs așteaptă' : count($items) . ' produse așteaptă' }} în zona de recepție să fie puse pe rafturi</span>
  </div>

  <div class="tms-card table-scroll">
    <table class="table align-middle tms-table putaway-table">
      <thead>
        <tr>
          <th>În recepție de la</th>
          <th>Cod</th>
          <th>Produs</th>
          <th class="num">Cantitate</th>
          <th>Raft sugerat</th>
          <th></th>
        </tr>
      </thead>
      <tbody>
        @forelse ($items as $item)
          @php $suggested = $suggestions[$item->productCode] ?? null; @endphp
          <tr data-product="{{ $item->productCode }}" data-name="{{ $item->productName }}" data-quantity="{{ $item->quantity }}" data-unit="{{ $item->unit }}" data-suggested="{{ $suggested }}">
            <td class="mono">{{ $item->since->format('d.m H:i') }}</td>
            <td class="mono fw-medium">{{ $item->productCode }}</td>
            <td>{{ $item->productName }}</td>
            <td class="num">{{ Quantity::format($item->quantity) }} {{ $item->unit }}</td>
            <td class="mono">{{ $suggested ?? '— niciun raft liber' }}</td>
            <td class="text-end"><button type="button" class="btn btn-sm btn-primary" data-action="putaway">Depozitează</button></td>
          </tr>
        @empty
          <tr><td colspan="6" class="text-center cell-muted py-4">Nimic de depozitat. Marfa recepționată apare aici până o pui pe un raft.</td></tr>
        @endforelse
      </tbody>
    </table>
  </div>

  @include('warehouse::modal', ['racks' => $racks])
</div>
@endsection
