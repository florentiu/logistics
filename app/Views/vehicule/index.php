<?= $this->extend('layouts/admin') ?>

<?= $this->section('content') ?>
<div class="planner" data-module="vehicles">
  <!-- Stânga: mașinile flotei proprii -->
  <section class="planner-col">
    <div class="planner-heading">Flota proprie</div>
    <div class="vehicle-list" data-ref="vehicles"></div>
  </section>

  <!-- Mijloc: mașina selectată, încărcată în 3D -->
  <section class="planner-col planner-main">
    <div class="tms-card summary" data-ref="summary"></div>
    <div class="viewport" data-ref="viewport"></div>
  </section>

  <!-- Dreapta: opririle, în ordinea livrării -->
  <section class="planner-col">
    <div class="tms-card stops-panel">
      <div class="tms-card-head"><h2>Opriri</h2><span class="small text-body-secondary">în ordinea livrării</span></div>
      <div class="stops-list" data-ref="stops"></div>
      <div class="stops-foot">
        Se încarcă invers: ultima oprire stă lângă cabină, prima lângă uși.
        Comenzile se mută între mașini din <a href="<?= site_url('planificare') ?>">Planificare</a>.
      </div>
    </div>
  </section>
</div>
<?= $this->endSection() ?>
