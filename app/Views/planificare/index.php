<?= $this->extend('layouts/admin') ?>

<?= $this->section('content') ?>
<div class="board-page" data-module="planning">
  <div class="board-toolbar">
    <span data-ref="phase"></span>
    <span class="board-stats" data-ref="stats"></span>

    <div class="board-actions">
      <div class="btn-group btn-group-sm" role="group" aria-label="Vizualizare">
        <button type="button" class="btn btn-outline-secondary active" data-view="board">Coloane</button>
        <button type="button" class="btn btn-outline-secondary" data-view="map">Hartă</button>
      </div>
      <button type="button" class="btn btn-sm btn-outline-secondary" data-action="clear-moves">Anulează mutările</button>
      <button type="button" class="btn btn-sm btn-primary" data-action="confirm" data-ref="confirm">Confirmă planul</button>
    </div>
  </div>

  <div class="board" data-ref="board"></div>
  <div class="board-map" data-ref="map" hidden></div>
</div>
<?= $this->endSection() ?>
