<?= $this->extend('layouts/admin') ?>

<?= $this->section('content') ?>
<form data-module="settings" novalidate>
  <div class="settings-grid" data-ref="cards"></div>

  <div class="settings-actions">
    <button type="submit" class="btn btn-primary">Salvează</button>
    <button type="button" class="btn btn-outline-secondary" data-action="defaults">Valori implicite</button>
    <button type="button" class="btn btn-outline-danger ms-auto" data-action="reset-demo">Resetează datele demo</button>
  </div>
</form>
<?= $this->endSection() ?>
