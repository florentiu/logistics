@php
  /**
   * @var array<string, array<int, array<int, \Tms\Warehouse\Location>>> $rows    rând → coloană → nivel → raft
   * @var array<string, list<\Tms\Warehouse\StockItem>>                 $stock   locație → ce e în ea
   * @var int                                                           $blocked câte locații sunt blocate
   * @var string                                                        $q
   */
  use App\Search\Search;
  use Tms\Shared\Quantity;

  $needle = Search::normalize($q);
  $match  = static fn (string $code, array $items) => $needle !== '' && (str_contains(Search::normalize($code), $needle)
      || array_any($items, static fn ($i) => str_contains(Search::normalize("{$i->productCode} {$i->productName}"), $needle)));
@endphp
@extends('layouts.admin')

@section('content')
<div class="locations-page" data-module="warehouse">
  <div class="page-toolbar">
    <form method="get" action="{{ url('warehouse/locations') }}" class="d-flex flex-wrap gap-2" data-ref="filters">
      <input type="search" name="q" value="{{ $q }}" class="form-control form-control-sm" placeholder="Caută locația sau produsul" aria-label="Caută">
      <button type="submit" class="btn btn-sm btn-outline-secondary">Caută</button>
    </form>
    <span class="rack-legend">
      <span class="rack-key">Liberă</span>
      <span class="rack-key is-used">Ocupată</span>
      <span class="rack-key is-blocked">Blocată</span>
    </span>
    <span class="ms-auto small text-body-secondary">{{ $blocked === 1 ? 'O locație blocată' : "{$blocked} locații blocate" }} · un click pe o locație o blochează sau o deblochează</span>
  </div>

  @forelse ($rows as $row => $columns)
    <section class="tms-card rack-row">
      <header class="tms-card-head"><h2>Rândul {{ $row }}</h2></header>
      <div class="table-scroll">
        <div class="rack-grid" style="--columns: {{ count($columns) }}">
          @foreach (array_reverse(array_keys(reset($columns)), true) as $level)
            @foreach ($columns as $column => $levels)
              @if (! isset($levels[$level]))
                <span class="rack-cell is-none" aria-hidden="true"></span>
                @continue
              @endif
              @php
                $location = $levels[$level];
                $items    = $stock[$location->code] ?? [];
              @endphp
              <button type="button" @class(['rack-cell', 'is-used' => $items !== [], 'is-blocked' => $location->isBlocked(), 'is-match' => $match($location->code, $items)])
                data-action="location" data-code="{{ $location->code }}" data-reason="{{ $location->blockedReason }}"
                title="{{ $location->code }}{{ $location->isBlocked() ? " · blocată: {$location->blockedReason}" : '' }}{{ $items ? ' · ' . implode(', ', array_map(static fn ($i) => "{$i->productName} " . Quantity::format($i->quantity) . " {$i->unit}", $items)) : '' }}">
                <span class="mono rack-code">{{ $location->code }}</span>
                @if ($location->isBlocked())
                  <span class="rack-what">Blocată</span>
                @elseif ($items)
                  <span class="rack-what"><span class="mono">{{ $items[0]->productCode }}</span> · {{ Quantity::format($items[0]->quantity) }}{{ count($items) > 1 ? ' +' . (count($items) - 1) : '' }}</span>
                @else
                  <span class="rack-what">liberă</span>
                @endif
              </button>
            @endforeach
          @endforeach
        </div>
      </div>
    </section>
  @empty
    <div class="tms-card p-4 text-center cell-muted">Depozitul nu are încă locații.</div>
  @endforelse

  @include('warehouse::modal', ['racks' => []])
</div>
@endsection
