@php
  /** @var list<int> $docks rampele depozitului */
@endphp
{{-- Fereastra pașilor (src/pages/inbound.js): numărul auto, rampa, anularea, lămurirea diferențelor --}}
<div class="modal fade" tabindex="-1" data-ref="modal" aria-hidden="true" data-docks="{{ implode(',', $docks) }}">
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
</div>
