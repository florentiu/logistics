@php
  /** @var list<\Tms\Warehouse\Location> $racks rafturile în care se poate pune marfă */
@endphp
{{-- Fereastra pașilor (src/pages/warehouse.js): depozitarea pe un raft, blocarea și deblocarea unei locații --}}
<div class="modal fade" tabindex="-1" data-ref="modal" aria-hidden="true">
  <div class="modal-dialog">
    <form class="modal-content" data-ref="modal-form">
      <div class="modal-header"><h2 class="modal-title fs-6" data-ref="modal-title"></h2><button type="button" class="btn-close" data-bs-dismiss="modal" aria-label="Închide"></button></div>
      <div class="modal-body" data-ref="modal-body"></div>
      <div class="modal-footer">
        <button type="button" class="btn btn-sm btn-outline-secondary" data-bs-dismiss="modal">Renunță</button>
        <button type="submit" class="btn btn-sm btn-primary" data-ref="modal-submit">Salvează</button>
      </div>
    </form>
  </div>
  <datalist id="racks">
    @foreach ($racks as $rack)
      <option value="{{ $rack->code }}"></option>
    @endforeach
  </datalist>
</div>
