<?= $this->extend('layouts/admin') ?>

<?= $this->section('content') ?>
<div class="trips-page" data-module="trips">
  <aside class="trips-panel">
    <div class="trips-summary" data-ref="summary"></div>
    <div class="trips-list" data-ref="trips"></div>
  </aside>
  <div class="trips-map" data-ref="map"></div>
</div>
<?= $this->endSection() ?>
