<?= $this->extend('layouts/admin') ?>

<?= $this->section('content') ?>
<div class="labels-page" data-module="labels">
  <!-- Stânga: cursele și comenzile, cu coletele lor -->
  <aside class="tms-card labels-panel">
    <div class="labels-tools">
      <input type="search" class="form-control form-control-sm" placeholder="Caută comandă, client, oraș" aria-label="Caută" data-ref="search">
      <label class="labels-date">Livrare <input type="date" class="form-control form-control-sm" data-ref="date"></label>
    </div>
    <div class="labels-list" data-ref="list"></div>
  </aside>

  <!-- Dreapta: foaia coletului ales -->
  <section class="tms-card labels-preview">
    <header class="labels-preview-head" data-ref="head"></header>
    <div class="labels-body">
      <!-- Formularul foii: completat automat, se poate corecta de mână -->
      <form class="labels-form" data-ref="form" novalidate></form>
      <div class="labels-stage" data-ref="stage">
        <div class="labels-frame-wrap" data-ref="wrap">
          <iframe title="Previzualizarea foii coletului" data-ref="frame"></iframe>
        </div>
      </div>
    </div>
    <footer class="labels-actions">
      <button type="button" class="btn btn-sm btn-outline-secondary" data-action="prev" aria-label="Coletul anterior">‹ Anterior</button>
      <button type="button" class="btn btn-sm btn-outline-secondary" data-action="next" aria-label="Coletul următor">Următor ›</button>
      <span class="ms-auto"></span>
      <a class="btn btn-sm btn-outline-secondary" data-ref="order-all" target="_blank" rel="noopener">Toate foile comenzii</a>
      <a class="btn btn-sm btn-outline-secondary" data-ref="open" target="_blank" rel="noopener">Deschide</a>
      <button type="button" class="btn btn-sm btn-primary" data-action="print">Printează foaia</button>
    </footer>
  </section>
</div>
<?= $this->endSection() ?>
