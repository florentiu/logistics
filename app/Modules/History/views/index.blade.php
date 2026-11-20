@php
  /**
   * @var list<\Tms\History\Entry> $entries  acțiunile zilei, cele mai noi întâi
   * @var array<string, string>    $filters
   */
@endphp
@extends('layouts.admin')

@section('content')
<div>
  <div class="page-toolbar">
    <form method="get" action="{{ url('history') }}" class="d-flex flex-wrap gap-2">
      <input type="date" name="date" value="{{ $filters['date'] }}" class="form-control form-control-sm" aria-label="Ziua">
      <input type="search" name="q" value="{{ $filters['q'] }}" class="form-control form-control-sm" placeholder="Caută comanda sau coletul" aria-label="Caută">
      <button type="submit" class="btn btn-sm btn-outline-secondary">Caută</button>
    </form>

    <span class="ms-auto small text-body-secondary">{{ count($entries) }} {{ count($entries) === 1 ? 'acțiune' : 'acțiuni' }}</span>
  </div>

  <div class="tms-card table-scroll">
    <table class="table table-striped table-hover align-middle tms-table history-table">
      <thead>
        <tr>
          <th>Ora</th>
          <th>Utilizator</th>
          <th>Acțiune</th>
          <th>Pentru</th>
          <th>Ce s-a schimbat</th>
        </tr>
      </thead>
      <tbody>
        @forelse ($entries as $entry)
          <tr>
            <td class="mono">{{ $entry->at->format('H:i:s') }}</td>
            <td>{{ $entry->actor->name }}</td>
            <td>{{ $entry->action->title() }}</td>
            <td class="mono fw-medium">{{ $entry->subject }}</td>
            <td class="history-what">{{ $entry->description() }}</td>
          </tr>
        @empty
          <tr><td colspan="5" class="text-center cell-muted py-4">Nicio acțiune în ziua aleasă.</td></tr>
        @endforelse
      </tbody>
    </table>
  </div>
</div>
@endsection
