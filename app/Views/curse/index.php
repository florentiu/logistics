<?= $this->extend('layouts/admin') ?>

<?= $this->section('content') ?>
<div class="trips-page" data-module="trips">
  <aside class="trips-panel">
    <div class="trips-summary" data-ref="summary"></div>
    <div class="trips-list" data-ref="trips"></div>
  </aside>
  <div class="trips-map" data-ref="map"></div>
</div>

<!-- Declarațiile RO e-Transport pentru o cursă -->
<div class="modal fade" id="etransport-modal" tabindex="-1" aria-labelledby="etransport-title" aria-hidden="true">
  <div class="modal-dialog modal-xl modal-dialog-scrollable">
    <div class="modal-content">
      <div class="modal-header">
        <h2 class="modal-title fs-5" id="etransport-title">e-Transport</h2>
        <button type="button" class="btn-close" data-bs-dismiss="modal" aria-label="Închide"></button>
      </div>
      <div class="modal-body" data-ref="etr-body"></div>
      <div class="modal-footer" data-ref="etr-footer"></div>
    </div>
  </div>
</div>
<?= $this->endSection() ?>
