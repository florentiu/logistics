@php
  /**
   * @var ?string                  $date      ziua planului (null: niciun plan confirmat încă)
   * @var ?\DateTimeImmutable      $confirmed când s-a confirmat planul zilei
   * @var list<\Tms\Loading\Load>  $loads     mașinile, apoi transportatorii
   */
  use Tms\Loading\LoadStatus;

  $loaded = count(array_filter($loads, static fn ($l) => $l->status() === LoadStatus::Loaded));
@endphp
@extends('layouts.admin')

@section('content')
<div class="loading-page" data-module="loading">
  <div class="page-toolbar">
    <form method="get" action="{{ url('warehouse/loading') }}" class="d-flex flex-wrap align-items-center gap-2" data-ref="filters">
      <label class="small text-body-secondary" for="plan-date">Planul din</label>
      <input type="date" id="plan-date" name="date" value="{{ $date }}" class="form-control form-control-sm">
    </form>
    @if ($confirmed)
      <span class="small text-body-secondary">confirmat la {{ $confirmed->format('d.m H:i') }}</span>
    @endif
    @if ($loads)
      <span class="ms-auto small text-body-secondary">{{ $loaded }} din {{ count($loads) }} încărcate</span>
    @endif
  </div>

  @forelse ($loads as $load)
    @php $status = $load->status(); @endphp
    <section class="tms-card load-card" data-load="{{ $load->key }}" data-date="{{ $load->planDate }}" data-title="{{ $load->title }}">
      <header class="tms-card-head">
        <h2>{{ $load->title }}</h2>
        <span class="small text-body-secondary">
          {{ $load->isFleet() ? ($load->vehicle?->driver ?: 'Mașina proprie') : 'Transportator' }}
          · {{ count($load->orders) === 1 ? 'o comandă' : count($load->orders) . ' comenzi' }}
          · {{ $load->parcels() === 1 ? 'un colet' : $load->parcels() . ' colete' }}
        </span>
        <span @class(['status-chip', "is-{$status->tone()}" => $status->tone() !== ''])>
          <span class="statusbar-dot" aria-hidden="true"></span>{{ $status->title() }}@if ($status === LoadStatus::Picking): {{ count($load->waiting()) }} de cules @endif
        </span>
        <span class="ms-auto">
          @if ($load->loaded)
            <span class="small text-body-secondary">la {{ $load->loaded->at->format('d.m H:i') }}, {{ $load->loaded->by }}</span>
          @else
            <button type="button" class="btn btn-sm btn-primary" data-action="load" @disabled($status !== LoadStatus::Ready)>Încărcată</button>
          @endif
        </span>
      </header>
      <div class="table-scroll">
        <table class="table align-middle tms-table load-table">
          <thead>
            <tr>
              <th class="num" title="Ordinea în care intră în mașină">#</th>
              @if ($load->isFleet())<th class="num">Oprirea</th>@endif
              <th>Comanda</th>
              <th>Client</th>
              <th>Localitate</th>
              <th class="num">Colete</th>
              <th>Culegere</th>
            </tr>
          </thead>
          <tbody>
            @foreach ($load->orders as $i => $o)
              <tr>
                <td class="num cell-muted">{{ $i + 1 }}</td>
                @if ($load->isFleet())<td class="num">{{ $o->stop ?? '—' }}</td>@endif
                <td class="mono fw-medium">{{ $o->order->number }}</td>
                <td>{{ $o->order->client }}</td>
                <td>{{ $o->order->city }}</td>
                <td class="num">{{ count($o->order->packages) }}</td>
                <td><span @class(['status-chip', "is-{$o->tone()}" => $o->tone() !== ''])><span class="statusbar-dot" aria-hidden="true"></span>{{ $o->state() }}</span></td>
              </tr>
            @endforeach
          </tbody>
        </table>
      </div>
      @if ($load->isFleet())
        <p class="load-hint">Se încarcă în ordinea de sus: ultima oprire intră prima, ca prima livrare să fie la ușă.</p>
      @endif
    </section>
  @empty
    <div class="tms-card text-center cell-muted py-5">
      @if ($date === null)
        Niciun plan confirmat încă. Încărcăturile apar după confirmarea planului (Planificare).
      @else
        Planul din {{ implode('.', array_reverse(explode('-', $date))) }} nu e confirmat sau nu are nimic de încărcat.
      @endif
    </div>
  @endforelse
</div>
@endsection
