@php
  /**
   * @var \Illuminate\Pagination\LengthAwarePaginator $orders  comenzile paginii (array-uri)
   * @var array<string, mixed>   $totals
   * @var array<string, string>  $zones
   * @var array<string, string>  $methods
   * @var array<string, array>   $transport
   * @var array<string, string>  $schedule
   * @var list<int>              $perPages
   * @var array<string, mixed>   $filters
   * @var string|null            $message
   */
  $fmt  = static fn ($n, int $d = 0) => number_format((float) $n, $d, ',', '.');
  $page = $orders->currentPage();
  $per  = $filters['pe_pagina'];
  $from = $totals['orders'] ? ($page - 1) * $per + 1 : 0;
  $to   = min($page * $per, (int) $totals['orders']);
@endphp
@extends('layouts.admin')

@section('content')
<div data-module="orders" data-schedule="{{ json_encode($schedule) }}">
  @if ($message)
    <div class="alert alert-success alert-dismissible fade show py-2 small" role="status">
      {{ $message }}
      <button type="button" class="btn-close py-2" data-bs-dismiss="alert" aria-label="Închide"></button>
    </div>
  @endif

  <div class="page-toolbar">
    <form method="get" action="{{ url('comenzi') }}" class="d-flex flex-wrap gap-2" data-ref="filters">
      <input type="date" name="data" value="{{ $filters['data'] }}" class="form-control form-control-sm" aria-label="Ziua">
      <input type="search" name="q" value="{{ $filters['q'] }}" class="form-control form-control-sm" placeholder="Caută nr., client sau oraș" aria-label="Caută">
      <select name="zona" class="form-select form-select-sm" aria-label="Zonă">
        <option value="">Toate zonele</option>
        @foreach ($zones as $id => $name)
          <option value="{{ $id }}" @selected($filters['zona'] === $id)>{{ $name }}</option>
        @endforeach
      </select>
      <select name="metoda" class="form-select form-select-sm" aria-label="Transport">
        <option value="">Toate transporturile</option>
        @foreach ($methods as $id => $name)
          <option value="{{ $id }}" @selected($filters['metoda'] === $id)>{{ $name }}</option>
        @endforeach
      </select>
      <select name="pe_pagina" class="form-select form-select-sm" aria-label="Pe pagină">
        @foreach ($perPages as $n)
          <option value="{{ $n }}" @selected($per === $n)>{{ $n }} pe pagină</option>
        @endforeach
      </select>
      <button type="submit" class="btn btn-sm btn-outline-secondary">Caută</button>
    </form>

    <span class="ms-auto" data-ref="phase"></span>
    <form method="post" action="{{ url('comenzi/simuleaza') }}">
      @csrf
      <button type="submit" class="btn btn-sm btn-primary">Simulează o comandă nouă</button>
    </form>
  </div>

  <div class="tms-card table-scroll">
    <table class="table table-striped table-hover align-middle tms-table orders-table">
      <thead>
        <tr>
          <th>Nr.</th>
          <th>Ora</th>
          <th>Client</th>
          <th>Localitate</th>
          <th>Zonă</th>
          <th class="num">Colete</th>
          <th class="num">Volum</th>
          <th>Transport</th>
          <th>Motiv</th>
          <th></th>
        </tr>
      </thead>
      <tbody>
        @foreach ($orders as $o)
          <tr data-order="{{ $o['number'] }}">
            <td class="mono fw-medium">{{ $o['number'] }}</td>
            <td>{{ substr($o['received_at'], 11, 5) }}</td>
            <td>{{ $o['client'] }}</td>
            <td>{{ $o['city'] }}, {{ $o['county'] }}</td>
            <td>{{ $zones[$o['zone']] ?? $o['zone'] }}</td>
            <td class="num">{{ $fmt($o['parcels']) }}</td>
            <td class="num">{{ $fmt($o['volume_m3'], 1) }} m³</td>
            @php $t = $transport[$o['number']]; @endphp
            <td>
              @if ($t['method'] === 'maine')
                <span class="badge text-bg-light border">Mâine</span>
              @elseif ($t['method'])
                <span class="badge method-badge method-badge-{{ $t['method'] }}">{{ Tms\Planning\Planner::METHOD_ONE[$t['method']] }}</span>
              @else
                <span class="cell-muted">—</span>
              @endif
            </td>
            <td class="cell-muted orders-reason">{{ $t['reason'] }}</td>
            <td><a class="btn btn-sm btn-outline-secondary icon-btn" href="{{ url('foi-colete?colet=' . $o['number'] . '-01') }}" title="Foi colete" aria-label="Foi colete pentru {{ $o['number'] }}"><svg class="icon" viewBox="0 0 24 24"><path d="M3 12V4a1 1 0 0 1 1-1h8l9 9-9 9z"/><circle cx="7.5" cy="7.5" r="1.5"/></svg></a></td>
          </tr>
        @endforeach

        @if (! $orders)
          <tr><td colspan="10" class="text-center cell-muted py-4">Nicio comandă pentru filtrele alese.</td></tr>
        @endif
      </tbody>
    </table>
  </div>

  <div class="d-flex flex-wrap align-items-center gap-3 mt-3">
    <span class="small text-body-secondary">
      @if ($totals['orders'])
        {{ $fmt($from) }}–{{ $fmt($to) }} din {{ $fmt($totals['orders']) }} comenzi · {{ $fmt($totals['parcels']) }} colete · {{ $fmt($totals['m3'], 1) }} m³
      @else
        0 comenzi
      @endif
    </span>
    <div class="ms-auto">{{ $orders->onEachSide(2)->links('pagination.tms') }}</div>
  </div>
</div>
@endsection
