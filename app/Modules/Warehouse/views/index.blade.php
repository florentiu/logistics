@php
  /**
   * @var list<array{code: string, name: string, unit: string, total: float, receiving: float, dispatch: float, racks: array<string, float>}> $products
   * @var int    $total câte produse are stocul, fără filtru
   * @var string $q
   */
  use Tms\Shared\Quantity;
@endphp
@extends('layouts.admin')

@section('content')
<div class="stock-page" data-module="warehouse">
  <div class="page-toolbar">
    <form method="get" action="{{ url('warehouse') }}" class="d-flex flex-wrap gap-2" data-ref="filters">
      <input type="search" name="q" value="{{ $q }}" class="form-control form-control-sm" placeholder="Caută codul, produsul sau locația" aria-label="Caută">
      <button type="submit" class="btn btn-sm btn-outline-secondary">Caută</button>
    </form>
    <span class="ms-auto small text-body-secondary">{{ count($products) }} din {{ $total }} produse</span>
  </div>

  <div class="tms-card table-scroll">
    <table class="table align-middle tms-table stock-table">
      <thead>
        <tr>
          <th>Cod</th>
          <th>Produs</th>
          <th>UM</th>
          <th class="num">Total</th>
          <th class="num">În recepție</th>
          <th class="num">La expediere</th>
          <th>Pe rafturi</th>
        </tr>
      </thead>
      <tbody>
        @forelse ($products as $p)
          <tr>
            <td class="mono fw-medium">{{ $p['code'] }}</td>
            <td>{{ $p['name'] }}</td>
            <td>{{ $p['unit'] }}</td>
            <td class="num fw-medium">{{ Quantity::format($p['total']) }}</td>
            <td class="num">
              @if ($p['receiving'] > 0)
                <a href="{{ url('warehouse/putaway') }}" class="status-chip is-warning" title="De depozitat"><span class="statusbar-dot" aria-hidden="true"></span>{{ Quantity::format($p['receiving']) }}</a>
              @else
                <span class="cell-muted">—</span>
              @endif
            </td>
            <td class="num">
              @if ($p['dispatch'] > 0)
                <a href="{{ url('warehouse/picking') }}" title="Culeasă, așteaptă încărcarea">{{ Quantity::format($p['dispatch']) }}</a>
              @else
                <span class="cell-muted">—</span>
              @endif
            </td>
            <td>
              <span class="stock-places">
                @foreach ($p['racks'] as $code => $quantity)
                  <a class="stock-place" href="{{ url('warehouse/locations?' . http_build_query(['q' => $code])) }}"><span class="mono">{{ $code }}</span> {{ Quantity::format($quantity) }}</a>
                @endforeach
              </span>
            </td>
          </tr>
        @empty
          <tr><td colspan="7" class="text-center cell-muted py-4">
            {{ $total === 0 ? 'Stocul e gol. Marfa intră aici la recepția sosirilor, apoi se depozitează pe rafturi.' : 'Niciun produs pentru căutarea aleasă.' }}
          </td></tr>
        @endforelse
      </tbody>
    </table>
  </div>
</div>
@endsection
