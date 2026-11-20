@php
  /** @var \Tms\Inbound\Arrival $arrival */
  use Tms\Inbound\ArrivalStatus;
  use Tms\Shared\Quantity;

  $open = $arrival->status === ArrivalStatus::Unloading;
  $back = url('inbound?' . http_build_query(['date' => $arrival->expectedAt->format('Y-m-d')]));
@endphp
@extends('layouts.admin')

@section('content')
<div class="receive-page" data-module="inbound">
  <div class="page-toolbar">
    <a class="btn btn-sm btn-outline-secondary" href="{{ $back }}">← Sosirile zilei</a>
    <span class="ms-auto"><span @class(['status-chip', "is-{$arrival->status->tone()}" => $arrival->status->tone() !== ''])><span class="statusbar-dot" aria-hidden="true"></span>{{ $arrival->status->title() }}</span></span>
  </div>

  <section class="tms-card receive-facts">
    <dl>
      <div><dt>Aviz</dt><dd class="mono fw-medium">{{ $arrival->number }}</dd></div>
      <div><dt>Furnizor</dt><dd>{{ $arrival->supplier }}@if ($arrival->supplierCui)<span class="receive-sub mono">CUI {{ $arrival->supplierCui }}</span>@endif</dd></div>
      <div><dt>Programată</dt><dd>{{ $arrival->expectedAt->format('d.m.Y, H:i') }}–{{ $arrival->slotEnd()->format('H:i') }}</dd></div>
      <div><dt>Rampa</dt><dd>{{ $arrival->dock ?? '—' }}</dd></div>
      <div><dt>Nr. auto</dt><dd class="mono">{{ $arrival->plate ?? '—' }}</dd></div>
      <div><dt>La poartă · la rampă · recepție</dt><dd class="mono">{{ $arrival->arrivedAt?->format('H:i') ?? '—' }} · {{ $arrival->dockedAt?->format('H:i') ?? '—' }} · {{ $arrival->receivedAt?->format('H:i') ?? '—' }}</dd></div>
    </dl>
  </section>

  @if (! $open && $arrival->receivedAt === null)
    <div class="alert alert-info small">Recepția se face după ce camionul trage la rampă ({{ $arrival->status->title() }} acum).</div>
  @endif
  @if ($arrival->resolvedAt !== null)
    <div class="alert alert-success small">Diferențe lămurite la {{ $arrival->resolvedAt->format('d.m H:i') }}: {{ $arrival->resolution }}</div>
  @endif

  <form class="tms-card table-scroll" data-ref="receive-form" data-arrival="{{ $arrival->id }}" data-back="{{ $back }}" novalidate>
    <table class="table align-middle tms-table receive-table">
      <thead>
        <tr>
          <th>Cod</th>
          <th>Produs</th>
          <th>UM</th>
          <th class="num">Anunțat</th>
          <th class="num">Primit</th>
          <th class="num">Deteriorat</th>
          <th>Diferență</th>
        </tr>
      </thead>
      <tbody>
        @foreach ($arrival->lines as $line)
          <tr data-line="{{ $line->code }}" data-expected="{{ $line->expected }}" data-unit="{{ $line->unit }}">
            <td class="mono">{{ $line->code }}</td>
            <td>{{ $line->name }}</td>
            <td>{{ $line->unit }}</td>
            <td class="num">{{ Quantity::format($line->expected) }}</td>
            @if ($open)
              <td class="num"><input type="number" class="form-control form-control-sm num-input" name="received" value="{{ $line->expected }}" min="0" step="any" required aria-label="Primit: {{ $line->name }}"></td>
              <td class="num"><input type="number" class="form-control form-control-sm num-input" name="damaged" value="0" min="0" step="any" aria-label="Deteriorat: {{ $line->name }}"></td>
              <td class="cell-muted" data-ref="issue">—</td>
            @else
              <td class="num">{{ $line->received !== null ? Quantity::format($line->received) : '—' }}</td>
              <td class="num">{{ Quantity::format($line->damaged) }}</td>
              <td @class(['cell-muted' => ! $line->hasIssue(), 'text-danger' => $line->hasIssue()])>{{ $line->hasIssue() ? $line->issue() : '—' }}</td>
            @endif
          </tr>
        @endforeach
      </tbody>
    </table>
    @if ($open)
      <div class="receive-actions">
        <span class="small text-body-secondary" data-ref="summary"></span>
        <button type="submit" class="btn btn-primary btn-sm">Confirmă recepția</button>
      </div>
    @endif
  </form>
</div>
@endsection
