@php
  /** @var list<\Tms\Inbound\Arrival> $arrivals recepționate cu diferențe nelămurite, cele mai vechi întâi */
  use Tms\Shared\Quantity;
@endphp
@extends('layouts.admin')

@section('content')
<div class="issues-page" data-module="inbound">
  <div class="page-toolbar">
    <span class="small text-body-secondary">{{ count($arrivals) === 1 ? 'O sosire' : count($arrivals) . ' sosiri' }} cu diferențe nelămurite (lipsă, în plus, deteriorat)</span>
  </div>

  <div class="tms-card table-scroll">
    <table class="table align-middle tms-table issues-table">
      <thead>
        <tr>
          <th>Recepționată</th>
          <th>Aviz</th>
          <th>Furnizor</th>
          <th>Diferențe</th>
          <th></th>
        </tr>
      </thead>
      <tbody>
        @forelse ($arrivals as $a)
          <tr data-arrival="{{ $a->id }}" data-number="{{ $a->number }}">
            <td class="mono">{{ $a->receivedAt?->format('d.m H:i') }}</td>
            <td class="mono fw-medium"><a href="{{ url("inbound/receive/{$a->id}") }}">{{ $a->number }}</a></td>
            <td>{{ $a->supplier }}</td>
            <td>
              <ul class="issue-lines">
                @foreach ($a->issues() as $line)
                  <li><span>{{ $line->name }}</span> <span class="text-danger">{{ $line->issue() }}</span> <span class="cell-muted">din {{ Quantity::format($line->expected) }} {{ $line->unit }}</span></li>
                @endforeach
              </ul>
            </td>
            <td class="text-end"><button type="button" class="btn btn-sm btn-outline-secondary" data-action="resolve">Lămurită</button></td>
          </tr>
        @empty
          <tr><td colspan="5" class="text-center cell-muted py-4">Nicio diferență nelămurită. Aici apar sosirile recepționate cu lipsuri, plusuri sau marfă deteriorată.</td></tr>
        @endforelse
      </tbody>
    </table>
  </div>

  @include('inbound::modal', ['docks' => []])
</div>
@endsection
